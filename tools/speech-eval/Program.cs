using System.Diagnostics;
using System.Globalization;
using IGL.Core.Config;
using IGL.Core.Voice;
using IGL.Game.Speech.Vosk;
using IGL.SpeechEval;

const string Usage = """
    speech-eval <wav-folder> <model-folder> [--vocab]

      wav-folder    16 kHz mono 16-bit WAV files. Expected phrases come from expected.tsv
                    (file <tab> phrase [<tab> group <tab> condition <tab> speaker]; phrase "-"
                    or group "nonsense" = must be rejected), or else from the file names:
                    two_b_main__take1.wav means "two b main".
      model-folder  an unpacked Vosk model
      --vocab       also list grammar words the model does not know

    Writes results.csv and summary.txt into the wav folder. Keep that folder local: it holds voices.
    """;

const int ChunkSamples = 800; // 50 ms, as the game feeds it

var vocabulary = args.Contains("--vocab");
var paths = args.Where(a => a != "--vocab").ToArray();
if (paths.Length != 2 || !Directory.Exists(paths[0]))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var (folder, modelPath) = (paths[0], paths[1]);
var config = new Balance();
var clips = Clip.Load(folder);
if (clips.Count == 0)
{
    Console.Error.WriteLine($"No clips in {folder}.\n\n{Usage}");
    return 2;
}

var clock = Stopwatch.StartNew();
VoskEngine engine;
try
{
    engine = new VoskEngine(modelPath, Grammar.Json());
}
catch (InvalidOperationException e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

var loadMs = clock.Elapsed.TotalMilliseconds;
var rows = new List<Row>();
var rejected = new List<string>();
double slowestChunk = 0, audioSeconds = 0, decodeMs = 0;

using (engine)
{
    foreach (var clip in clips)
    {
        short[] pcm;
        try
        {
            pcm = WavFile.Read(Path.Combine(folder, clip.File));
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            rejected.Add($"{clip.File}: {e.Message}");
            continue;
        }

        engine.Reset();
        for (var at = 0; at < pcm.Length; at += ChunkSamples)
        {
            var chunk = pcm[at..Math.Min(at + ChunkSamples, pcm.Length)];
            clock.Restart();
            engine.Accept(chunk);
            engine.Partial();
            var ms = clock.Elapsed.TotalMilliseconds;
            slowestChunk = Math.Max(slowestChunk, ms);
            decodeMs += ms;
        }

        clock.Restart();
        var final = engine.Final();
        var latency = clock.Elapsed.TotalMilliseconds;
        decodeMs += latency;
        audioSeconds += pcm.Length / 16000.0;
        rows.Add(new Row(clip, final.Text, final.Confidence, latency, config));
    }
}

foreach (var line in rejected) Console.Error.WriteLine($"REJECTED {line}");
if (rows.Count == 0) return 1;

var summary = $"""
    Clips: {rows.Count} tested, {rejected.Count} rejected
    Model and recogniser load: {loadMs:F0} ms
    Grammar: {Grammar.Phrases().Count} phrases, {Grammar.Json().Length} characters of JSON
    Decoding: {decodeMs / 1000:F1} s for {audioSeconds:F1} s of audio, slowest 50 ms chunk {slowestChunk:F0} ms
    MinConfidence: {config.MinConfidence}

    {Report.Summary(rows)}
    """;

if (vocabulary)
{
    using var model = new global::Vosk.Model(modelPath); // the engine above proved this folder loads
    var words = Grammar.Phrases().Where(p => p != Grammar.Unknown)
        .SelectMany(p => p.Split(' ')).Distinct().ToList();
    var missing = words.Where(w => model.FindWord(w) < 0).ToList();
    summary += $"\nGrammar words: {words.Count}, unknown to the model: " +
               (missing.Count == 0 ? "none" : string.Join(' ', missing)) + "\n";
}

File.WriteAllText(Path.Combine(folder, "results.csv"), Report.Csv(rows));
File.WriteAllText(Path.Combine(folder, "summary.txt"), summary);
Console.WriteLine(summary);
return rejected.Count == 0 ? 0 : 1;

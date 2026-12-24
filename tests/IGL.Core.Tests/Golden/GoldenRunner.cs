using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Session;
using IGL.Core.Tests.Helpers;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Golden;

/// <summary>One input as written in a golden file. Only the fields its Type needs are set.</summary>
internal sealed record GoldenInput(
    double At, string Type, double? Onset = null, string? Text = null, float? Conf = null,
    ZoneId? Zone = null, int? Count = null, OrderId? Order = null, string? Initials = null,
    StaffCommandId? Cmd = null, float? Floor = null)
{
    public InputEvent ToEvent() => Type switch
    {
        "press" => new ButtonPressed(At),
        "release" => new ButtonReleased(At),
        "calibration" => new CalibrationDone(At, Floor!.Value),
        "say" => new SpeechFinal(At, Onset!.Value, Text!, Conf!.Value),
        "key" => new KeyboardCall(At, Zone, Count, Order),
        "initials" => new InitialsSubmitted(At, Initials!),
        "staff" => new StaffCommand(At, Cmd!.Value),
        _ => throw new NotSupportedException($"Unknown golden input type '{Type}'."),
    };
}

internal sealed record GoldenFile(
    int Schema, ulong Seed, string BalanceHash, double Step,
    IReadOnlyList<GoldenInput> Inputs, IReadOnlyList<string> Events);

/// <summary>Plays a golden file's inputs into a real engine and compares the event log.</summary>
internal static class GoldenRunner
{
    public const string UpdateVariable = "IGL_GOLDEN_UPDATE";
    public const int Schema = 1;
    private const double MaxSeconds = 200;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    /// <summary>Goldens are read from the source tree, so an update writes the file that gets committed.</summary>
    public static string PathOf(string name, [CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, name + ".json");

    public static GoldenFile Load(string name) =>
        JsonSerializer.Deserialize<GoldenFile>(File.ReadAllText(PathOf(name)), Json)!;

    /// <summary>Ticks a fixed step until the session has reset once.</summary>
    public static IReadOnlyList<string> Play(GoldenFile golden)
    {
        var engine = new SessionEngine(
            new Balance(), new SeededRngFactory(), new InMemoryStore(), new FixedDayProvider(), golden.Seed);
        var pending = new Queue<GoldenInput>(golden.Inputs.OrderBy(i => i.At));
        var log = new List<string>();

        for (double spent = 0; spent < MaxSeconds; spent += golden.Step)
        {
            double next = engine.Snapshot().Now + golden.Step;
            var due = new List<InputEvent>();
            while (pending.Count > 0 && pending.Peek().At <= next)
            {
                due.Add(pending.Dequeue().ToEvent());
            }

            IReadOnlyList<GameEvent> events = engine.Tick(golden.Step, due);
            log.AddRange(events.Select(GoldenFormat.Line));
            if (events.Any(e => e is ResetCompleted))
            {
                Assert.True(pending.Count == 0, $"{pending.Count} inputs were never delivered: the session reset first.");
                return log;
            }
        }

        throw new InvalidOperationException($"No reset within {MaxSeconds} s of play.");
    }

    /// <summary>Null when the logs match, otherwise a message naming the first differing line.</summary>
    public static string? FirstDifference(IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        for (int i = 0; i < Math.Max(expected.Count, actual.Count); i++)
        {
            string want = i < expected.Count ? expected[i].TrimEnd('\r') : "<end of log>";
            string got = i < actual.Count ? actual[i].TrimEnd('\r') : "<end of log>";
            if (!string.Equals(want, got, StringComparison.Ordinal))
            {
                return $"first difference at event line {i + 1}\n  expected: {want}\n  actual:   {got}";
            }
        }

        return null;
    }

    /// <summary>Rewriting needs the file (or "all") to be named, and is never allowed on a build server.</summary>
    public static bool UpdateRequested(string name, string? variable, string? ci) =>
        string.IsNullOrEmpty(ci) && (variable == "all" || variable == name);

    public static void Verify(string name)
    {
        GoldenFile golden = Load(name);
        Assert.Equal(Schema, golden.Schema);
        string hash = GoldenFormat.BalanceHash(new Balance());

        if (UpdateRequested(name, Environment.GetEnvironmentVariable(UpdateVariable),
                Environment.GetEnvironmentVariable("CI")))
        {
            Save(name, golden with { BalanceHash = hash, Events = Play(golden) });

            // Failing on purpose: a run that rewrote expectations has proved nothing.
            Assert.Fail($"{name}.json was rewritten. Review the diff, unset {UpdateVariable} and run again.");
        }

        Assert.True(golden.BalanceHash == hash,
            $"{name}: Balance changed (golden {golden.BalanceHash}, now {hash}). See docs/testing.md section 3.");
        string? difference = FirstDifference(golden.Events, Play(golden));
        Assert.True(difference is null, $"{name}: {difference}");
    }

    private static void Save(string name, GoldenFile golden) =>
        File.WriteAllText(PathOf(name), JsonSerializer.Serialize(golden, Json).Replace("\r\n", "\n") + "\n");
}

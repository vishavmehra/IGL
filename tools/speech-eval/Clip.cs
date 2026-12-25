namespace IGL.SpeechEval;

/// <summary>One file to test. Phrase "-" (or group "nonsense") means nothing should be accepted.</summary>
public sealed record Clip(string File, string Phrase, string Group, string Condition, string Speaker)
{
    public const string ListName = "expected.tsv";

    public bool Nonsense => Phrase == "-" || Group == "nonsense";

    /// <summary>
    /// From expected.tsv (file, phrase, then optional group, condition, speaker, tab separated) when the
    /// folder has one, else from names like two_b_main__anything.wav.
    /// </summary>
    public static IReadOnlyList<Clip> Load(string folder)
    {
        var list = Path.Combine(folder, ListName);
        if (System.IO.File.Exists(list))
        {
            return System.IO.File.ReadAllLines(list)
                .Where(line => line.Trim().Length > 0 && !line.StartsWith('#'))
                .Select(line => line.Split('\t'))
                .Select(f => f.Length >= 2
                    ? new Clip(f[0], f[1], Field(f, 2), Field(f, 3), Field(f, 4))
                    : throw new InvalidDataException($"{ListName}: no tab in line '{f[0]}'"))
                .ToList();
        }

        return Directory.EnumerateFiles(folder, "*.wav")
            .Select(Path.GetFileName)
            .Order(StringComparer.Ordinal)
            .Select(name => new Clip(name!,
                Path.GetFileNameWithoutExtension(name!).Split("__")[0].Replace('_', ' '), "-", "-", "-"))
            .ToList();
    }

    private static string Field(string[] fields, int at) =>
        at < fields.Length && fields[at].Length > 0 ? fields[at] : "-";
}

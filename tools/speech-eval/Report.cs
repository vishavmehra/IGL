using System.Globalization;
using System.Text;

namespace IGL.SpeechEval;

/// <summary>CSV and summary of docs/voice-pipeline.md section 13.</summary>
public static class Report
{
    public static string Csv(IEnumerable<Row> rows)
    {
        var csv = new StringBuilder(
            "file,expected_intent,recognised_text,parsed_intent,correct,latency_ms,condition,speaker,confidence,group\n");
        foreach (var r in rows)
        {
            csv.AppendLine(string.Join(',', new[]
            {
                r.Clip.File, r.Expected, r.Text, r.Parsed, r.Correct ? "1" : "0",
                r.LatencyMs.ToString("F0", CultureInfo.InvariantCulture), r.Clip.Condition, r.Clip.Speaker,
                r.Confidence.ToString("F3", CultureInfo.InvariantCulture), r.Clip.Group,
            }.Select(Quote)));
        }

        return csv.ToString();
    }

    public static string Summary(IReadOnlyList<Row> rows)
    {
        var text = new StringBuilder();
        var real = rows.Where(r => !r.Clip.Nonsense).ToList();
        var nonsense = rows.Where(r => r.Clip.Nonsense).ToList();

        text.AppendLine($"Intent accuracy (game phrases): {Share(real.Count(r => r.Correct), real.Count)}");
        text.AppendLine($"False accept (nonsense):        {Share(nonsense.Count(r => !r.Correct), nonsense.Count)}");
        text.AppendLine($"Say again (game phrases):       {Share(real.Count(r => r.Parsed == Row.None), real.Count)}");

        var latency = rows.Select(r => r.LatencyMs).Order().ToList();
        text.AppendLine($"Final result latency ms: p50 {Percentile(latency, 50):F0}, p95 {Percentile(latency, 95):F0}, " +
                        $"max {latency[^1]:F0}");

        var confidences = rows.Where(r => r.Text.Length > 0).Select(r => (double)r.Confidence).Order().ToList();
        if (confidences.Count > 0)
        {
            text.AppendLine($"Confidence: min {confidences[0]:F2}, p10 {Percentile(confidences, 10):F2}, " +
                            $"p50 {Percentile(confidences, 50):F2}, below 1.0 in " +
                            $"{confidences.Count(c => c < 1.0)} of {confidences.Count}");
        }

        text.AppendLine().AppendLine("Confidence floor  ->  accuracy / false accept");
        foreach (var floor in new[] { 0.0, 0.4, 0.55, 0.7, 0.85 })
        {
            text.AppendLine($"  {floor.ToString("F2", CultureInfo.InvariantCulture)}: " +
                            $"{Share(real.Count(r => r.ParsedAt(floor) == r.Expected), real.Count)} / " +
                            $"{Share(nonsense.Count(r => r.ParsedAt(floor) != Row.None), nonsense.Count)}");
        }

        Group(text, "By group", rows, r => r.Clip.Group);
        Group(text, "By condition", rows, r => r.Clip.Condition);
        Group(text, "By speaker", rows, r => r.Clip.Speaker);

        text.AppendLine().AppendLine("Confusions (expected -> parsed), most frequent first");
        foreach (var g in rows.Where(r => !r.Correct).GroupBy(r => (r.Expected, r.Parsed))
                     .OrderByDescending(g => g.Count()).ThenBy(g => g.Key.Expected, StringComparer.Ordinal))
        {
            var heard = string.Join("; ", g.Select(r => $"'{r.Clip.Phrase}' heard '{r.Text}' {r.Confidence:F2}"));
            text.AppendLine($"  {g.Count()}x {g.Key.Expected} -> {g.Key.Parsed}: {heard}");
        }

        return text.ToString();
    }

    private static void Group(StringBuilder text, string title, IEnumerable<Row> rows, Func<Row, string> by)
    {
        text.AppendLine().AppendLine(title);
        foreach (var g in rows.GroupBy(by).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            text.AppendLine($"  {g.Key}: {Share(g.Count(r => r.Correct), g.Count())}");
        }
    }

    private static string Share(int part, int whole) =>
        whole == 0 ? "n/a" : $"{part}/{whole} ({100.0 * part / whole:F1}%)";

    private static double Percentile(IReadOnlyList<double> sorted, int percent) =>
        sorted[Math.Max(0, (int)Math.Ceiling(sorted.Count * percent / 100.0) - 1)];

    private static string Quote(string field) =>
        field.Contains(',') || field.Contains('"') ? $"\"{field.Replace("\"", "\"\"")}\"" : field;
}

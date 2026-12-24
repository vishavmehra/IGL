using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace IGL.Core.Leaderboard;

/// <summary>String conversion only; the shell owns the file.</summary>
public static class LeaderboardJson
{
    // Parser safety limits, not tuning numbers. A full board is well under 200 KB.
    private const int MaxJsonLength = 1_000_000;
    private const int MaxInitialsLength = 12;   // room for the default tag plus its number
    private const int MaxTextLength = 40;
    private const int MaxCounter = 1_000_000_000;

    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string Serialize(LeaderboardData data) => JsonSerializer.Serialize(data, Options);

    public static LeaderboardReadResult Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxJsonLength) return Corrupt();
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return Corrupt();

            var schema = 0;   // v0 files had no schema field
            if (root.TryGetProperty("schema", out var field) &&
                (field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out schema) || schema < 0))
                return Corrupt();
            if (schema > LeaderboardData.CurrentSchema)
                return new(new LeaderboardData(), LeaderboardReadStatus.NewerSchema, schema);

            var data = root.Deserialize<LeaderboardData>(Options);
            if (data is null) return Corrupt();
            Repair(data);
            var status = schema < LeaderboardData.CurrentSchema
                ? LeaderboardReadStatus.Migrated
                : LeaderboardReadStatus.Ok;
            return new(data, status, schema);
        }
        catch (Exception e) when (e is JsonException or ArgumentException or InvalidOperationException)
        {
            return Corrupt();
        }
    }

    private static LeaderboardReadResult Corrupt() =>
        new(new LeaderboardData(), LeaderboardReadStatus.Corrupt, null);

    // A hand-edited file can hold anything that still deserialises.
    private static void Repair(LeaderboardData data)
    {
        data.Schema = LeaderboardData.CurrentSchema;
        data.Day = IsDay(data.Day) ? data.Day : "";
        data.Entries = RepairEntries(data.Entries, LeaderboardEntry.VoiceMode);
        data.KeyboardEntries = RepairEntries(data.KeyboardEntries, LeaderboardEntry.KeyboardMode);
        data.AllTimeBest = RepairBest(data.AllTimeBest);
        data.PreviousBest = RepairBest(data.PreviousBest);

        var history = (data.DailyHistory ?? new()).Where(h => h is not null && IsDay(h.Day)).ToList();
        foreach (var day in history)
        {
            day.Plays = Math.Clamp(day.Plays, 0, MaxCounter);
            day.ReactionsMs = (day.ReactionsMs ?? new()).Where(ms => ms >= 0).ToList();
        }

        data.DailyHistory = history;
    }

    private static AllTimeBest? RepairBest(AllTimeBest? best) =>
        best is not null && IsTag(best.Initials) && IsDay(best.Day) ? best : null;

    private static List<LeaderboardEntry> RepairEntries(List<LeaderboardEntry>? entries, string mode) =>
        (entries ?? new())
            .Where(e => e is not null && IsTag(e.Initials))
            .Select(e => e with
            {
                Title = Cut(e.Title),
                At = Cut(e.At),
                FastestMs = e.FastestMs is < 0 ? null : e.FastestMs,
                Mode = mode,
                Seq = Math.Clamp(e.Seq, 0, MaxCounter),
            })
            .OrderByDescending(e => e.Score)   // stable sort; Seq keeps the earlier player first on ties
            .ThenBy(e => e.Seq)
            .ToList();

    private static bool IsTag(string? text) =>
        !string.IsNullOrEmpty(text) && text.Length <= MaxInitialsLength && text.All(InitialsFilter.IsInitialChar);

    private static bool IsDay(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static string Cut(string? text) =>
        text is null ? "" : text.Length <= MaxTextLength ? text : text[..MaxTextLength];
}

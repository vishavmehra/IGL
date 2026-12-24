using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IGL.Core.Config;

namespace IGL.Core.Leaderboard;

public static class LeaderboardModel
{
    public static void Rollover(LeaderboardData data, DateOnly today, Balance cfg)
    {
        var day = DayKey(today);
        if (data.Day != day)
        {
            ClearToday(data);
            data.Day = day;
        }

        // Also covers files saved before PreviousBest existed, before today's scores overwrite the best.
        if (data.AllTimeBest is { } best && best.Day != data.Day) data.PreviousBest = best;

        TrimOldest(data.DailyHistory, cfg.HistoryDays);
    }

    public static int Add(LeaderboardData data, LeaderboardEntry entry, DateOnly today, Balance cfg)
    {
        Rollover(data, today, cfg);
        var keyboard = entry.Mode == LeaderboardEntry.KeyboardMode;
        var list = keyboard ? data.KeyboardEntries : data.Entries;
        var seq = data.Entries.Concat(data.KeyboardEntries).Select(e => e.Seq).DefaultIfEmpty(0).Max() + 1;

        // After every equal score, so the earlier player keeps the higher place.
        var index = list.FindIndex(e => e.Score < entry.Score);
        if (index < 0) index = list.Count;
        list.Insert(index, entry with { Seq = seq });
        if (list.Count > cfg.DailySamplesCap)
            list.RemoveRange(cfg.DailySamplesCap, list.Count - cfg.DailySamplesCap);

        if (!keyboard && (data.AllTimeBest is null || entry.Score > data.AllTimeBest.Score))
            data.AllTimeBest = new AllTimeBest(entry.Initials, entry.Score, data.Day);

        return index < cfg.DailySamplesCap ? index + 1 : 0;
    }

    public static void RecordPlay(LeaderboardData data, int? fastestMs, DateOnly today, Balance cfg)
    {
        Rollover(data, today, cfg);
        var history = data.DailyHistory.Find(h => h.Day == data.Day);
        if (history is null)
        {
            history = new DayHistory { Day = data.Day };
            data.DailyHistory.Add(history);
            TrimOldest(data.DailyHistory, cfg.HistoryDays);
        }

        history.Plays++;
        if (fastestMs is >= 0) history.ReactionsMs.Add(fastestMs.Value);
        TrimOldest(history.ReactionsMs, cfg.DailySamplesCap);
    }

    public static int? Percentile(LeaderboardData data, int fastestMs, DateOnly today)
    {
        var day = DayKey(today);
        var samples = data.DailyHistory.Find(h => h.Day == day)?.ReactionsMs;
        if (samples is null || samples.Count == 0) return null;
        var slower = samples.Count(ms => ms > fastestMs);
        return (int)Math.Round(100.0 * slower / samples.Count, MidpointRounding.AwayFromZero);
    }

    public static IReadOnlyList<LeaderboardEntry> Top(LeaderboardData data, bool keyboard, Balance cfg) =>
        (keyboard ? data.KeyboardEntries : data.Entries).Take(cfg.DisplayTopN).ToArray();

    public static string NextDefaultTag(LeaderboardData data, Balance cfg)
    {
        var prefix = cfg.SkipInitialsPrefix;
        var used = data.Entries.Concat(data.KeyboardEntries).Count(e =>
            e.Initials.Length > prefix.Length && e.Initials.StartsWith(prefix, StringComparison.Ordinal));
        return prefix + (used + 1).ToString(CultureInfo.InvariantCulture);
    }

    public static bool RemoveLast(LeaderboardData data)
    {
        var last = data.Entries.Concat(data.KeyboardEntries).MaxBy(e => e.Seq);
        if (last is null) return false;
        if (data.KeyboardEntries.Remove(last)) return true;

        data.Entries.Remove(last);
        // Staff remove bad entries; one must not live on in the all-time line.
        if (data.AllTimeBest == new AllTimeBest(last.Initials, last.Score, data.Day))
        {
            // The list is sorted, so the first entry is today's best; on a tie the earlier holder stays.
            var next = data.Entries.FirstOrDefault();
            data.AllTimeBest = next is null || data.PreviousBest?.Score >= next.Score
                ? data.PreviousBest
                : new AllTimeBest(next.Initials, next.Score, data.Day);
        }

        return true;
    }

    public static void ClearToday(LeaderboardData data)
    {
        // Cleared entries can no longer be removed one by one, so the best they set is now permanent.
        data.PreviousBest = data.AllTimeBest;
        data.Entries.Clear();
        data.KeyboardEntries.Clear();
    }

    private static string DayKey(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void TrimOldest<T>(List<T> list, int keep)
    {
        if (list.Count > keep) list.RemoveRange(0, list.Count - keep);
    }
}

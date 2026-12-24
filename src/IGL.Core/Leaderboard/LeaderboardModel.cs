using System;
using System.Collections.Generic;
using IGL.Core.Config;

namespace IGL.Core.Leaderboard;

public static class LeaderboardModel
{
    public static void Rollover(LeaderboardData data, DateOnly today, Balance cfg) =>
        throw new NotImplementedException();

    public static int Add(LeaderboardData data, LeaderboardEntry entry, DateOnly today, Balance cfg) =>
        throw new NotImplementedException();

    public static void RecordPlay(LeaderboardData data, int? fastestMs, DateOnly today, Balance cfg) =>
        throw new NotImplementedException();

    public static int? Percentile(LeaderboardData data, int fastestMs, DateOnly today) =>
        throw new NotImplementedException();

    public static IReadOnlyList<LeaderboardEntry> Top(LeaderboardData data, bool keyboard, Balance cfg) =>
        throw new NotImplementedException();

    public static string NextDefaultTag(LeaderboardData data, Balance cfg) => throw new NotImplementedException();

    public static bool RemoveLast(LeaderboardData data) => throw new NotImplementedException();

    public static void ClearToday(LeaderboardData data) => throw new NotImplementedException();
}

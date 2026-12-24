namespace IGL.Core.Leaderboard;

/// <summary>For NewerSchema and Corrupt, Data is fresh: the shell backs the file up and starts clean.</summary>
public sealed record LeaderboardReadResult(LeaderboardData Data, LeaderboardReadStatus Status, int? FoundSchema);

namespace IGL.Core.Leaderboard;

public enum LeaderboardReadStatus
{
    Ok,
    Migrated,
    NewerSchema,
    Corrupt,
}

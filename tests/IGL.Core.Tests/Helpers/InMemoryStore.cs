using IGL.Core.Leaderboard;

namespace IGL.Core.Tests.Helpers;

public sealed class InMemoryStore : ILeaderboardStore
{
    public LeaderboardData Data { get; private set; } = new();

    public int Saves { get; private set; }

    public LeaderboardData Load() => Data;

    public void Save(LeaderboardData data)
    {
        Data = data;
        Saves++;
    }
}

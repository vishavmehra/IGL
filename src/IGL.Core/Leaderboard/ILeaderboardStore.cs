namespace IGL.Core.Leaderboard;

public interface ILeaderboardStore
{
    LeaderboardData Load();
    void Save(LeaderboardData data);
}

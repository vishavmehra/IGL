using System.Collections.Generic;

namespace IGL.Core.Leaderboard;

public sealed record AllTimeBest(string Initials, int Score, string Day);

public sealed class DayHistory
{
    public string Day { get; set; } = "";
    public int Plays { get; set; }
    public List<int> ReactionsMs { get; set; } = new();
}

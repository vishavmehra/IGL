using System.Collections.Generic;

namespace IGL.Core.Leaderboard;

/// <summary>Shape of user://leaderboard.json. Properties so System.Text.Json works without options.</summary>
public sealed class LeaderboardData
{
    public const int CurrentSchema = 1;

    public int Schema { get; set; } = CurrentSchema;
    public string Day { get; set; } = "";       // yyyy-MM-dd
    public List<LeaderboardEntry> Entries { get; set; } = new();
    public List<LeaderboardEntry> KeyboardEntries { get; set; } = new();
    public AllTimeBest? AllTimeBest { get; set; }
    public AllTimeBest? PreviousBest { get; set; }   // best that staff "remove last" cannot undo
    public List<DayHistory> DailyHistory { get; set; } = new();
}

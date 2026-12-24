namespace IGL.Core.Leaderboard;

public sealed record LeaderboardEntry
{
    public string Initials { get; init; } = "";
    public int Score { get; init; }
    public string Title { get; init; } = "";
    public int? FastestMs { get; init; }
    public string Mode { get; init; } = VoiceMode;
    public string At { get; init; } = "";       // yyyy-MM-dd
    public int Seq { get; init; }               // insertion order, for staff "remove last"

    public const string VoiceMode = "voice";
    public const string KeyboardMode = "keyboard";
}

namespace IGL.Core.Rules;

public sealed class ScoreSheet
{
    public int Total;
    public int CallPoints;
    public int OrderPoints;
    public int RoundPoints;
    public int Streak;
    public int RoundsWon;
    public double FastestReaction = double.MaxValue;
    public int CallsCorrect;
    public int CallsTotal;

    /// <summary>Events and views get copies so they cannot change the live sheet.</summary>
    public ScoreSheet Copy() => (ScoreSheet)MemberwiseClone();
}

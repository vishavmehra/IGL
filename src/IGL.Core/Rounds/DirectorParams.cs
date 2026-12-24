namespace IGL.Core.Rounds;

/// <summary>Difficulty levers for one round. Gap and RevealWindow are seconds.</summary>
public sealed record DirectorParams(double RevealWindow, double Gap, int MaxPerReveal, double FakeProbability);

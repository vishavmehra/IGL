namespace IGL.Game.Speech.Signal;

/// <summary>
/// One press of the button, in milliseconds after its release. Null means it did not happen (or has not
/// yet). Negative means before the release: the fast path.
/// </summary>
public sealed record VoiceLatencySample(double? FinalMs, double? OrderMs, double? MoveMs, double? ReplyMs);

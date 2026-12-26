using IGL.Core.Arena;
using IGL.Core.Voice;

namespace IGL.Core.Session;

/// <summary>Shell to Core. All times are session logic seconds (SessionView.Now).</summary>
public abstract record InputEvent(double At);

public sealed record ButtonPressed(double At) : InputEvent(At);
public sealed record ButtonReleased(double At) : InputEvent(At);
public sealed record SpeechOnset(double At) : InputEvent(At);
public sealed record SpeechFinal(double At, double OnsetAt, string Text, float Conf) : InputEvent(At);
public sealed record KeyboardCall(double At, ZoneId? Zone, int? Count, OrderId? Order) : InputEvent(At);
public sealed record InitialsSubmitted(double At, string Initials) : InputEvent(At);
public sealed record StaffCommand(double At, StaffCommandId Cmd) : InputEvent(At);
public sealed record CalibrationDone(double At, float NoiseFloorDb) : InputEvent(At);
/// <summary>The replayed clip has played to its end. Ignored outside Replay.</summary>
public sealed record ReplayFinished(double At) : InputEvent(At);

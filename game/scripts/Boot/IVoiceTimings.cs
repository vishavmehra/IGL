namespace IGL.Game.Boot;

/// <summary>
/// Voice latency for the debug overlay, in milliseconds after the button was released. The defaults
/// mean "not measured", so whoever times the voice path only has to implement this on CoreHost.
/// </summary>
public interface IVoiceTimings
{
    /// <summary>The last press: final text, order accepted, squad moving, voice reply started.</summary>
    (double? FinalMs, double? OrderMs, double? MoveMs, double? ReplyMs) LastPress => default;

    /// <summary>Release to squad moving, p between 0 and 1.</summary>
    double? MovePercentile(double p) => null;

    /// <summary>Release to voice reply starting, p between 0 and 1.</summary>
    double? ReplyPercentile(double p) => null;
}

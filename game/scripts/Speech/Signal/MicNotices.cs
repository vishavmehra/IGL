using IGL.Core.Config;

namespace IGL.Game.Speech.Signal;

public enum MicSay
{
    Nothing,
    Off,
    NoSound,
    Back,
}

/// <summary>What the player is told about the microphone, and for how long.</summary>
public sealed class MicNotices
{
    private const double OffSeconds = 4;
    private const double BackSeconds = 2.5;
    // Long before DeafWatch gives up: a player holding the button is talking to nobody.
    private const double HoldSeconds = 1.5;

    private MicSay _timed;
    private double _left;
    private double _held;

    /// <summary>Why the game is on the keyboard by its own choice; None when it is not.</summary>
    public VoiceReason Why { get; private set; }

    public MicSay Update(double delta, VoiceReason why, bool held, double silentSeconds)
    {
        _left -= delta;
        if ((why == VoiceReason.None) != (Why == VoiceReason.None))
        {
            _timed = why == VoiceReason.None ? MicSay.Back : MicSay.Off;
            _left = why == VoiceReason.None ? BackSeconds : OffSeconds;
        }

        Why = why;
        _held = held ? _held + delta : 0;
        if (_left > 0)
        {
            return _timed;
        }

        return why == VoiceReason.None && _held >= HoldSeconds && silentSeconds >= HoldSeconds
            ? MicSay.NoSound
            : MicSay.Nothing;
    }

    /// <summary>The headline at the moment of the switch.</summary>
    public static string Title(VoiceReason why) => why switch
    {
        VoiceReason.Deaf => Strings.UiMicOffDeaf,
        VoiceReason.DeviceGone => Strings.UiMicOffGone,
        VoiceReason.StartupGaveUp => Strings.UiMicOffSlow,
        _ => Strings.UiMicOffBroken,
    };

    /// <summary>The calm line on the start screen: why, and what to do.</summary>
    public static string Advice(VoiceReason why) => why switch
    {
        VoiceReason.Deaf => Strings.UiMicWhyDeaf,
        VoiceReason.DeviceGone => Strings.UiMicWhyGone,
        VoiceReason.StartupGaveUp => Strings.UiMicWhySlow,
        _ => Strings.UiMicWhyBroken,
    };
}

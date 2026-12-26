namespace IGL.Game.Speech.Signal;

/// <summary>
/// Keyboard mode while voice is unavailable, and back again afterwards, but only if the game switched
/// it itself: a choice made by staff or in the settings stays.
/// </summary>
public sealed class KeyboardFallback
{
    private bool _switched;
    private VoiceReason _why;

    /// <summary>Why the game chose the keyboard; None when voice or staff decide the mode.</summary>
    public VoiceReason Warning => _switched ? _why : VoiceReason.None;

    /// <param name="idle">Nobody is playing: the only time the way of playing may change back.</param>
    /// <returns>True when keyboard mode should be toggled now.</returns>
    public bool Update(bool voiceAvailable, bool keyboardMode, bool idle, VoiceReason why = VoiceReason.WorkerFailed)
    {
        if (!voiceAvailable)
        {
            _why = why;
            // Without a recogniser the keyboard is the only way to play, even if staff toggle it off.
            _switched |= !keyboardMode;
            return !keyboardMode;
        }

        if (!_switched || !idle)
        {
            return false;
        }

        // Forgotten only once seen off, so a toggle lost in a reset is sent again.
        _switched = keyboardMode;
        return keyboardMode;
    }
}

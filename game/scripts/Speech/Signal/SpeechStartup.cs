namespace IGL.Game.Speech.Signal;

/// <summary>
/// The wait for the speech model. Until it is ready a voice game would hear nothing, so none starts;
/// after a while the booth plays on the keyboard instead, and voice returns once the model is there.
/// </summary>
public sealed class SpeechStartup
{
    // A booth rule, not a game number: longer than a normal load, short enough to keep the queue.
    private const double LimitSeconds = 20;

    private readonly double _startedAt;
    private bool _ready;

    public SpeechStartup(double startedAt) => _startedAt = startedAt;

    /// <summary>Still waiting: not ready yet, and not yet given up on.</summary>
    public bool Loading => !_ready && !GaveUp;

    /// <summary>Too slow: treat voice as unavailable until it turns ready.</summary>
    public bool GaveUp { get; private set; }

    // Ready latches: a recogniser rebuilt later in the day must not lock the button again.
    public void Update(double now, bool ready)
    {
        _ready |= ready;
        GaveUp = !_ready && now - _startedAt >= LimitSeconds;
    }

    /// <summary>Whether a button press must be ignored. Keyboard mode needs no recogniser.</summary>
    public static bool Blocks(bool loading, bool keyboardMode, bool attract) => loading && !keyboardMode && attract;
}

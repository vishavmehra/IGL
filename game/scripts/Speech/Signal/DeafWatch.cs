namespace IGL.Game.Speech.Signal;

/// <summary>
/// A microphone that is denied, muted or dead delivers no frames or exact zeros while still being listed.
/// Decides from real sound alone, so reopening the stream cannot look like a recovery.
/// </summary>
public sealed class DeafWatch
{
    // Past MicWatch's 4 s of zeros: a short mute or a slow device start must not end voice.
    private const double DeafSeconds = 6.0;

    // Sound must keep coming this long before it is trusted again.
    private const double BackSeconds = 1.0;

    // Real frames arrive every few milliseconds; a longer hole starts the count again.
    private const double GapSeconds = 0.5;

    // A stream that went dead may only work again after it is opened once more.
    private const double ReopenSeconds = 10.0;

    private double _soundAt;
    private double _runStart;
    private double _openedAt;
    private double _updatedAt;

    // A frame this long is a load or a stall: nobody was listening, so it is not silence.
    private const double StallSeconds = 1.0;

    public DeafWatch(double now) => Restart(now);

    public bool Deaf { get; private set; }

    /// <summary>A newly chosen device gets the full time to speak up.</summary>
    public void Restart(double now)
    {
        _soundAt = _runStart = _openedAt = _updatedAt = now;
        Deaf = false;
    }

    /// <param name="sound">Samples that were not exactly zero arrived since the last call.</param>
    /// <returns>True when the stream should be opened again now.</returns>
    public bool Update(double now, bool sound)
    {
        double gap = now - _updatedAt;
        _updatedAt = now;
        if (gap > StallSeconds)
        {
            _soundAt += gap;
            _openedAt += gap;
        }

        if (sound)
        {
            if (now - _soundAt > GapSeconds)
            {
                _runStart = now;
            }

            _soundAt = now;
            Deaf &= now - _runStart < BackSeconds;
            return false;
        }

        if (!Deaf && now - _soundAt >= DeafSeconds)
        {
            Deaf = true;
            _openedAt = now;
        }

        if (!Deaf || now - _openedAt < ReopenSeconds)
        {
            return false;
        }

        _openedAt = now;
        return true;
    }
}

namespace IGL.Game.Speech.Signal;

/// <summary>
/// A booth must survive a headset being pulled out and put back: decides when voice is off and when the
/// stream should be opened again.
/// </summary>
public sealed class DeviceRecovery
{
    // A device list can be empty for a moment at start-up or during a replug.
    private const double LostSeconds = 3.0;

    // A device that has just appeared is not always ready to be opened.
    private const double BackSeconds = 1.0;

    private double? _noneSince;
    private double? _backSince;
    private bool _wantedMissing;

    /// <summary>No input device at all.</summary>
    public bool Gone { get; private set; }

    /// <param name="problem">The stream is not delivering sound.</param>
    /// <param name="anyNamed">The system lists an input besides the "Default" placeholder.</param>
    /// <param name="wantedPresent">The device staff chose is listed; true when none was chosen.</param>
    /// <returns>True when the stream should be opened again now.</returns>
    public bool Update(double now, bool problem, bool anyNamed, bool wantedPresent)
    {
        if (problem && !anyNamed)
        {
            _noneSince ??= now;
            Gone |= now - _noneSince >= LostSeconds;
        }
        else
        {
            _noneSince = null;
        }

        _wantedMissing |= !wantedPresent;

        // After a total loss any microphone will do; otherwise only the chosen one is worth a reopen.
        if (!anyNamed || !(Gone || (_wantedMissing && wantedPresent)))
        {
            _backSince = null;
            return false;
        }

        _backSince ??= now;
        if (now - _backSince < BackSeconds)
        {
            return false;
        }

        _backSince = null;
        Gone = false;
        _wantedMissing = !wantedPresent;
        return true;
    }
}

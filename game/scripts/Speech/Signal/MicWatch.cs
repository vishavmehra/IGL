namespace IGL.Game.Speech.Signal;

public enum MicFault { None, NoDevice, NoFrames, DigitalSilence }

/// <summary>Decides from arrival times alone whether the microphone is really delivering sound.</summary>
public sealed class MicWatch
{
    // Frames normally arrive every few milliseconds, so a full second without any is a dead stream.
    private const double NoFramesSeconds = 1.0;

    // A live microphone always has some noise. Exact zeros this long mean mute, wrong device or no
    // permission; shorter runs happen while a device is still starting up.
    private const double SilenceSeconds = 4.0;

    private double _lastFrames;
    private double? _zeroSince;
    private double? _lastSignal;

    public MicWatch(double now) => Restart(now);

    /// <summary>Call when the stream is opened or switched: the old device proves nothing about the new one.</summary>
    public void Restart(double now)
    {
        _lastFrames = now;
        _zeroSince = null;
        _lastSignal = null;
    }

    /// <param name="frames">Frames received since the previous call.</param>
    /// <param name="signal">True when any of those frames was not exactly zero.</param>
    /// <param name="namedDevice">The system lists an input besides the "Default" placeholder.</param>
    public MicFault Update(double now, int frames, bool signal, bool namedDevice)
    {
        if (frames > 0)
        {
            _lastFrames = now;
            if (signal)
            {
                _zeroSince = null;
                _lastSignal = now;
            }
            else
            {
                _zeroSince ??= now;
            }
        }

        // "Default" is listed even with nothing plugged in, but real sound outranks the list.
        bool live = _lastSignal is double heard && now - heard <= NoFramesSeconds;
        if (!namedDevice && !live) return MicFault.NoDevice;
        if (now - _lastFrames > NoFramesSeconds) return MicFault.NoFrames;
        if (_zeroSince is double since && now - since >= SilenceSeconds) return MicFault.DigitalSilence;
        return MicFault.None;
    }
}

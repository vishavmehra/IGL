using IGL.Core.Config;

namespace IGL.Game.Audio;

/// <summary>
/// Decides which spoken line starts now, waits, is dropped or cuts another one. No engine types and no
/// clock: the caller passes wall-clock seconds, so every rule can be unit-tested.
/// </summary>
public sealed class LineQueue
{
    // content.md 4: a line later than this feels like lag.
    private const double MaxWaitSeconds = 0.5;
    // Long enough to swallow an instant echo of a line, shorter than the gap between two real reactions.
    private const double RepeatSeconds = 3;

    private Line? _current;
    private Line? _pending;
    private string? _lastId;
    private double _lastAt;
    private bool _ducked;
    private bool _muted;

    private readonly record struct Line(string Id, int Rank, bool Teammate, double Seconds, double Until);

    /// <summary>A line was requested. Returns its id if it must start now, cutting whatever plays.</summary>
    public string? Offer(string id, VoiceEvent kind, double seconds, double now)
    {
        if (_muted || (id == _lastId && now - _lastAt < RepeatSeconds))
        {
            return null;
        }

        var line = new Line(id, Rank(kind), kind != VoiceEvent.Attract, seconds, now + MaxWaitSeconds);
        bool blocked = (_ducked && line.Teammate) || (IsBusy(now) && line.Rank < _current!.Value.Rank);
        if (!blocked)
        {
            return Start(line, now);
        }

        if (_pending is not Line waiting || now > waiting.Until || line.Rank >= waiting.Rank)
        {
            _pending = line;
        }

        return null;
    }

    /// <summary>Call every frame. Returns the id of a waiting line that can start now.</summary>
    public string? Update(double now)
    {
        if (_pending is not Line line)
        {
            return null;
        }

        if (now > line.Until)
        {
            _pending = null;
            return null;
        }

        return (_ducked && line.Teammate) || IsBusy(now) ? null : Start(line, now);
    }

    /// <summary>
    /// The talk button. A teammate heard by the microphone would be recognised as the player, so their
    /// lines stop rather than just get quieter. Returns true if the playing line must be stopped.
    /// </summary>
    public bool SetDucked(bool ducked, double now)
    {
        _ducked = ducked;
        if (!ducked || !IsBusy(now) || !_current!.Value.Teammate)
        {
            return false;
        }

        _current = null;
        return true;
    }

    /// <summary>Calibration measures the room, so nothing may play. The caller stops the audio.</summary>
    public void SetMuted(bool muted)
    {
        _muted = muted;
        if (muted)
        {
            Stop();
        }
    }

    /// <summary>Forgets the playing and waiting lines. The caller stops the audio.</summary>
    public void Stop()
    {
        _current = null;
        _pending = null;
    }

    /// <summary>Back to the state of a new queue, for the next visitor.</summary>
    public void Reset()
    {
        Stop();
        _lastId = null;
        _ducked = false;
        _muted = false;
    }

    private bool IsBusy(double now) => _current is Line line && now < line.Until;

    private string Start(Line line, double now)
    {
        // Anything still waiting ranks no higher than this line and would only be stale after it.
        _pending = null;
        _current = line with { Until = now + line.Seconds };
        _lastId = line.Id;
        _lastAt = now;
        return line.Id;
    }

    // The round verdict ranks above in-round chatter so it is never cut by it.
    private static int Rank(VoiceEvent kind) => kind switch
    {
        VoiceEvent.SessionEnd => 6,
        VoiceEvent.RoundWon or VoiceEvent.RoundLost or VoiceEvent.Clutch => 5,
        VoiceEvent.FriendlyFire => 4,
        VoiceEvent.RotateA or VoiceEvent.RotateB or VoiceEvent.Hold or VoiceEvent.PushMid
            or VoiceEvent.FallBack or VoiceEvent.LateOrder or VoiceEvent.ReadFake => 3,
        VoiceEvent.CallCorrect or VoiceEvent.CallCount2 or VoiceEvent.CallCount3
            or VoiceEvent.CallAdjacent or VoiceEvent.CallWrong => 2,
        VoiceEvent.SayAgain => 1,
        _ => 0,
    };
}

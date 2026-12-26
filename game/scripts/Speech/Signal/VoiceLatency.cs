using System;
using System.Collections.Generic;
using System.Linq;

namespace IGL.Game.Speech.Signal;

public enum MoveVerdict { Passed, Failed, NotMeasurable }

/// <summary>Times one voice command from button release to the squad moving. Wall-clock seconds.</summary>
public sealed class VoiceLatency
{
    // Enough for a whole booth hour's worth of percentiles without growing for ever.
    private const int Kept = 200;

    private readonly Queue<VoiceLatencySample> _past = new();
    private double? _released;
    private double? _final;
    private double? _order;
    private double? _move;
    private double? _reply;

    /// <summary>The press now being timed; null until it has been released.</summary>
    public VoiceLatencySample? Last => _released is not double from ? null
        : new VoiceLatencySample(Ms(_final, from), Ms(_order, from), Ms(_move, from), Ms(_reply, from));

    /// <summary>A new press closes the one before.</summary>
    public void Pressed()
    {
        // A press that brought nothing back (a tap, the keyboard) is not a measurement.
        if (Last is { } done && (done.FinalMs ?? done.OrderMs) is not null)
        {
            _past.Enqueue(done);
            if (_past.Count > Kept)
            {
                _past.Dequeue();
            }
        }

        _released = _final = _order = _move = _reply = null;
    }

    public void Released(double now) => _released ??= now;

    /// <summary>Wall seconds of that release, to time the press from another moment.</summary>
    public double? ReleasedAt => _released;

    public void Final(double now) => _final ??= now;

    public void OrderAccepted(double now) => _order ??= now;

    /// <summary>A voice line started. Only one after the words were understood answers them.</summary>
    public void Replied(double now)
    {
        if ((_final ?? _order) is not null)
        {
            _reply ??= now;
        }
    }

    /// <summary>The first frame in which the squad answers the order.</summary>
    public void Moved(double now)
    {
        if (_order is not null)
        {
            _move ??= now;
        }
    }

    /// <summary>
    /// AT-04: end of speech to squad movement within 1 s. Time lost to stalled frames can excuse a late move,
    /// but never turns it into a pass.
    /// </summary>
    public static MoveVerdict Judge(double moveMs, double stalledMs) =>
        moveMs <= 1000 ? MoveVerdict.Passed
        : moveMs - stalledMs <= 1000 ? MoveVerdict.NotMeasurable
        : MoveVerdict.Failed;

    public bool AwaitingMove => _order is not null && _move is null;

    /// <summary>p between 0 and 1, nearest rank, over finished presses. Null when there are none.</summary>
    public double? Percentile(Func<VoiceLatencySample, double?> what, double p)
    {
        var values = _past.Select(what).OfType<double>().Order().ToArray();
        return values.Length == 0 ? null
            : values[Math.Clamp((int)Math.Ceiling(p * values.Length) - 1, 0, values.Length - 1)];
    }

    public int Count(Func<VoiceLatencySample, double?> what) => _past.Select(what).OfType<double>().Count();

    private static double? Ms(double? at, double from) => at is double time ? (time - from) * 1000 : null;
}

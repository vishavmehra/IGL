using System;
using System.Collections.Generic;

namespace IGL.Game.Speech.Signal;

/// <summary>
/// What the logic clock read at a wall time. Core's clock drops time when a frame stalls, so "logic now
/// minus the event's wall age" lands too early: before the moment the player spoke at, even before the
/// reveal they were calling.
/// </summary>
public sealed class LogicClock
{
    // About half a minute of ticks; no recogniser answer is that late.
    private const int Kept = 2048;

    private readonly List<(double Wall, double Logic)> _ticks = new(Kept * 2);
    private readonly double _tickSeconds;

    public LogicClock(double tickSeconds) => _tickSeconds = tickSeconds;

    /// <summary>A tick that ran at wall time and left the logic clock at logic.</summary>
    public void Add(double wall, double logic)
    {
        if (_ticks.Count == Kept * 2) _ticks.RemoveRange(0, Kept);
        _ticks.Add((wall, logic));
    }

    /// <summary>
    /// The logic time on screen at this wall time: the last tick before it, moved on by at most one tick, as
    /// a stalled screen stands still. Null before the first tick.
    /// </summary>
    public double? At(double wall)
    {
        for (var i = _ticks.Count - 1; i >= 0; i--)
        {
            if (_ticks[i].Wall <= wall) return _ticks[i].Logic + Math.Min(wall - _ticks[i].Wall, _tickSeconds);
        }

        return _ticks.Count == 0 ? null : _ticks[0].Logic;
    }

    public void Clear() => _ticks.Clear();
}

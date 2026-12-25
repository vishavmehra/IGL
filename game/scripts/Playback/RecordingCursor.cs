using System.Collections.Generic;
using IGL.Core.Session;

namespace IGL.Game.Playback;

/// <summary>Walks a stretch of a recording, handing out each event once and the frame current then.</summary>
public sealed class RecordingCursor
{
    private readonly MatchRecorder _recording;
    private readonly double _from;
    private readonly double _to;
    private double _at;
    private int _next;

    public RecordingCursor(MatchRecorder recording, double from, double to)
    {
        _recording = recording;
        _from = from;
        _to = to;
        _at = from;
    }

    public bool Finished => _at >= _to;

    /// <summary>Seconds played since the start of the stretch.</summary>
    public double Elapsed => _at - _from;

    /// <summary>
    /// The squad plans made earlier in the same round, without which a stretch that starts mid-move
    /// would show bots walking with no route.
    /// </summary>
    public void Start(List<GameEvent> due)
    {
        var events = _recording.Events;
        int round = Frame().RoundIndex;
        for (_next = 0; _next < events.Count && events[_next].At < _from; _next++)
        {
            var (at, item) = events[_next];
            int frame = _recording.Frames.LastAt(at);
            if (item is SquadPlanChanged && frame >= 0 && _recording.Frames[frame].Item.RoundIndex == round)
            {
                due.Add(item);
            }
        }
    }

    /// <summary>Moves on by dt and adds the events that have now happened.</summary>
    public SessionView Advance(double dt, List<GameEvent> due)
    {
        _at = System.Math.Min(_to, _at + dt);
        var events = _recording.Events;
        while (_next < events.Count && events[_next].At <= _at)
        {
            due.Add(events[_next++].Item);
        }

        return Frame();
    }

    private SessionView Frame()
    {
        int i = _recording.Frames.LastAt(_at);
        return _recording.Frames[System.Math.Max(0, i)].Item;
    }
}

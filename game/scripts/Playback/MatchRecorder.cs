using System.Collections.Generic;
using IGL.Core.Session;

namespace IGL.Game.Playback;

/// <summary>
/// What the arena views were told during the match: snapshots at 20 Hz plus the events between them.
/// Core's snapshots and events are immutable copies, so only references are kept.
/// </summary>
public sealed class MatchRecorder
{
    private const double FrameSeconds = 1.0 / 20; // design-doc 17

    // A whole session (MaxSessionSeconds 150 at 20 Hz = 3000) plus the extra frames taken with events,
    // so the best call of round 1 is still there at the end.
    private const int FrameCapacity = 3600;
    private const int EventCapacity = 1024;

    private double _due;

    public SnapshotRing<SessionView> Frames { get; } = new(FrameCapacity);

    public SnapshotRing<GameEvent> Events { get; } = new(EventCapacity);

    /// <summary>One engine tick: its events, then its snapshot.</summary>
    public void Record(IReadOnlyList<GameEvent> events, SessionView view)
    {
        if (view.Phase is not (Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve))
        {
            return;
        }

        for (int i = 0; i < events.Count; i++)
        {
            Events.Add(view.Now, events[i]);
        }

        // A tick with an event always gets its frame: the HUD reads the points added from that frame.
        // The half millisecond absorbs the rounding of a 60 Hz sum, which would otherwise skip a tick.
        if (events.Count > 0 || view.Now >= _due - 0.0005)
        {
            Frames.Add(view.Now, view);
            _due = view.Now + FrameSeconds;
        }
    }

    public void Clear()
    {
        Frames.Clear();
        Events.Clear();
        _due = 0;
    }
}

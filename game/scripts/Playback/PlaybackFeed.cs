using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Core.Squad;

namespace IGL.Game.Playback;

public enum FeedSource
{
    Live,
    Replay,
    Demo,
}

/// <summary>
/// The one switch between the live game, the replay and the attract demo. Once per engine tick it
/// decides what the arena views (the stage) and the HUD are told.
/// </summary>
public sealed class PlaybackFeed
{
    private static readonly BotView[] NoBots = Array.Empty<BotView>();
    private static readonly RevealView[] NoReveals = Array.Empty<RevealView>();

    private readonly MatchRecorder _recorder = new();
    private readonly MatchRecorder[] _demos;
    private readonly Func<double, bool>? _hasClip;
    private readonly List<GameEvent> _played = new();
    private readonly List<GameEvent> _stage = new();
    private readonly List<GameEvent> _hud = new();
    private readonly List<GameEvent> _announce = new();
    private RecordingCursor? _cursor;
    private ReplayWindow? _window;
    private SessionView? _frame;
    private SessionView? _shown;
    private double _now;
    private int _demo;
    private bool _clipDue;
    private bool _endTold;

    public PlaybackFeed(ArenaGraph arena, Balance cfg, Func<double, bool>? hasClip = null)
    {
        _hasClip = hasClip;
        _demos = Enumerable.Range(0, DemoTimeline.Count).Select(i => DemoTimeline.Build(i, arena, cfg)).ToArray();
    }

    public FeedSource Source { get; private set; }

    public MatchRecorder Recorder => _recorder;

    /// <summary>For the stage views, in order, before StageView.</summary>
    public IReadOnlyList<GameEvent> StageEvents => _stage;

    public SessionView StageView { get; private set; } = null!;

    /// <summary>For the HUD, which follows the replay but stays with the live game during the demo.</summary>
    public IReadOnlyList<GameEvent> HudEvents => _hud;

    public SessionView HudView { get; private set; } = null!;

    /// <summary>Lines that everyone should hear and caption: the demo commander, or the team in a replay.</summary>
    public IReadOnlyList<GameEvent> Announce => _announce;

    /// <summary>Set on the one tick at which the player's recording (this onset) should start.</summary>
    public double? PlayClipOnset { get; private set; }

    /// <summary>Set on the one tick at which the player's clip has ended; with no clip, the recording.</summary>
    public bool ReplayEnded { get; private set; }

    /// <summary>One engine tick: the live events of it, then its snapshot.</summary>
    public void Step(IReadOnlyList<GameEvent> live, SessionView view, bool voicePlaying = false)
    {
        _stage.Clear();
        _hud.Clear();
        _announce.Clear();
        PlayClipOnset = null;
        double dt = Math.Clamp(view.Now - _now, 0, 0.1);   // a reset restarts the logic clock
        _now = view.Now;

        // Forget the last player before anything else can read the recording.
        bool reset = live.Any(e => e is ResetCompleted);
        if (reset)
        {
            _recorder.Clear();
        }

        _recorder.Record(live, view);

        var wanted = view.Phase switch
        {
            Phase.Attract => FeedSource.Demo,
            Phase.Replay => FeedSource.Replay,
            _ => FeedSource.Live,
        };
        if (wanted != Source || reset)
        {
            Switch(wanted, view);
        }

        if (Source == FeedSource.Demo && _cursor!.Finished)
        {
            _demo = (_demo + 1) % _demos.Length;
            StartDemo(view);
        }

        // Live events go to whoever is live now, after the clean-up, so none is lost or wiped.
        if (Source == FeedSource.Live)
        {
            _stage.AddRange(live);
        }

        if (Source != FeedSource.Replay)
        {
            _hud.AddRange(live);
        }

        SessionView stage = view;
        if (_cursor is not null)
        {
            stage = Advance(dt, view);
        }
        else if (Source != FeedSource.Live)
        {
            stage = Blank(view);   // nothing recorded to replay
        }

        StageView = stage;
        HudView = Source == FeedSource.Replay ? stage : view;

        // With nothing recorded to replay, it is over at once; Core keeps the title up long enough.
        ReplayEnded = Source == FeedSource.Replay && !_endTold
                      && (_window?.ClipAt is not null || (_cursor?.Finished ?? true))
                      && !_clipDue && PlayClipOnset is null && !voicePlaying;
        _endTold |= ReplayEnded;
    }

    private void Switch(FeedSource wanted, SessionView view)
    {
        bool hudWasReplaying = Source == FeedSource.Replay;
        Source = wanted;
        _cursor = null;
        _window = null;
        _frame = null;
        _clipDue = false;
        _endTold = false;
        Clean(_stage, view);
        if (hudWasReplaying || wanted == FeedSource.Replay)
        {
            Clean(_hud, view);
        }

        if (wanted == FeedSource.Demo)
        {
            _demo = 0;
            StartDemo(view);
        }
        else if (wanted == FeedSource.Replay
                 && ReplayWindow.Choose(view.Result?.BestCall, _recorder, _hasClip) is { } window)
        {
            _window = window;
            _cursor = new RecordingCursor(_recorder, window.From, window.To);
            _cursor.Start(_stage);
            _hud.AddRange(_stage.Where(e => e is SquadPlanChanged));
            _clipDue = window.ClipAt is not null;
        }
    }

    private void StartDemo(SessionView view)
    {
        if (_cursor is not null)
        {
            Clean(_stage, view);
        }

        _frame = null;
        _cursor = new RecordingCursor(_demos[_demo], 0, DemoTimeline.Seconds);
    }

    // The views forget what they were showing, and the squad snaps to its next place instead of gliding.
    private static void Clean(List<GameEvent> events, SessionView view) => events.Add(new ResetCompleted(view.Now));

    /// <summary>True when the views must be handed an empty snapshot before the next one.</summary>
    public static bool IsClean(GameEvent e) => e is ResetCompleted;

    /// <summary>An empty board in the same phase.</summary>
    public static SessionView Blank(SessionView view) => view with { Bots = NoBots, Reveals = NoReveals };

    private SessionView Advance(double dt, SessionView live)
    {
        _played.Clear();
        var frame = _cursor!.Advance(dt, _played);
        if (_clipDue && _cursor.Elapsed >= _window!.ClipAt!.Value - _window.From)
        {
            _clipDue = false;
            PlayClipOnset = _window.ClipOnset;
        }

        foreach (var e in _played)
        {
            if (e is VoiceLineRequested && (Source == FeedSource.Demo || _window!.TeamVoices))
            {
                _announce.Add(e);
                if (Source == FeedSource.Replay)
                {
                    _hud.Add(e);   // the HUD is not one of the host's listeners
                }

                continue;
            }

            _stage.Add(e);
            if (Source == FeedSource.Replay)
            {
                _hud.Add(e);
            }
        }

        // Copied only when the frame changes, not on every tick.
        if (!ReferenceEquals(frame, _frame) || _shown is null || _shown.KeyboardMode != live.KeyboardMode)
        {
            _frame = frame;
            _shown = frame with
            {
                KeyboardMode = live.KeyboardMode,
                HitIn = Source == FeedSource.Replay ? null : frame.HitIn, // the screen title sits there
            };
        }

        return _shown;
    }
}

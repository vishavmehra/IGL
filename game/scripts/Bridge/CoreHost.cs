using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Audio;
using IGL.Game.Board;
using IGL.Game.Boot;
using IGL.Game.Speech;
using IGL.Game.Speech.Signal;
using InputEvent = IGL.Core.Session.InputEvent;   // Godot has its own InputEvent

namespace IGL.Game.Bridge;

/// <summary>Owns the engine: ticks it at a fixed rate and passes what it says to the views.</summary>
public sealed partial class CoreHost : Node, IGameHost, IVoiceTimings
{
    private const double TickSeconds = 1.0 / 60;

    private readonly List<IGameView> _views = new();
    private readonly HashSet<(IGameView?, Type)> _logged = new();
    private readonly KeyboardFallback _fallback = new();
    private bool _keyboardLogged;
    // Sized for more than one tick ever brings, so they never grow during a game.
    private List<InputEvent> _queue = new(16);
    private List<InputEvent> _spare = new(16);
    private SessionEngine _engine = null!;
    private JsonLeaderboardStore _store = null!;
    private ISpeechSource _speech = null!;
    private readonly VoiceLatency _latency = new();
    private IReadOnlyList<BotView> _botsAtOrder = Array.Empty<BotView>();
    private double _now;

    /// <summary>Release-to-squad times of voice commands, for the debug overlay.</summary>
    public VoiceLatency Latency => _latency;

    (double? FinalMs, double? OrderMs, double? MoveMs, double? ReplyMs) IVoiceTimings.LastPress =>
        _latency.Last is { } last ? (last.FinalMs, last.OrderMs, last.MoveMs, last.ReplyMs) : default;

    double? IVoiceTimings.MovePercentile(double p) => _latency.Percentile(sample => sample.MoveMs, p);

    double? IVoiceTimings.ReplyPercentile(double p) => _latency.Percentile(sample => sample.ReplyMs, p);

    public override void _EnterTree() => VoiceLinePlayer.Started += OnReply;

    public override void _ExitTree() => VoiceLinePlayer.Started -= OnReply;

    private void OnReply(string lineId) => _latency.Replied(Wall());

    public ArenaGraph Arena { get; } = new();

    public Balance Config { get; private set; } = null!;

    public LeaderboardData Board => _store.Snapshot();

    public bool VoiceAvailable => _speech.Available;

    public VoiceReason VoiceWarning => _fallback.Warning;

    public bool VoiceLoading => _speech.Loading;

    public int AssumedOnsets => _speech.AssumedOnsets;

    // Playback/StageFeed plays the recording, in step with the replay; a view must not play it again.
    public IReplayAudioSource? ReplayAudio => null;

    public string? StorageProblem => _store.Problem;

    /// <summary>What the last Core tick cost, for the debug overlay and the soak log.</summary>
    public double LastTickMs { get; private set; }

    /// <summary>Latest snapshot; null before the first tick.</summary>
    public SessionView? View { get; private set; }

    public void Setup(SessionEngine engine, Balance config, JsonLeaderboardStore store, ISpeechSource speech)
    {
        _engine = engine;
        Config = config;
        _store = store;
        _speech = speech;
    }

    public void AddView(IGameView view)
    {
        try
        {
            view.Bind(this);
            _views.Add(view);
        }
        catch (Exception e)
        {
            Report(view, e);
        }
    }

    public void Send(Func<double, InputEvent> make)
    {
        var input = make(_now);
        switch (input)
        {
            case ButtonPressed or KeyboardCall:   // a typed order must not be timed against the last release
                _latency.Pressed();
                break;
            case ButtonReleased:
                _latency.Released(Wall());
                break;
            case SpeechFinal:
                _latency.Final(Wall());
                break;
        }

        _queue.Add(input);
    }

    public void Shutdown() => ForceReset("quit");

    private void ForceReset(string reason)
    {
        try
        {
            _engine.ForceReset(reason);
        }
        catch (Exception e)
        {
            Report(null, e);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        while (_speech.TryDequeue(out var make))
        {
            Send(make!);
        }

        var inputs = _queue;
        _queue = _spare;
        IReadOnlyList<GameEvent> events;
        SessionView view;
        try
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            events = _engine.Tick(TickSeconds, inputs);
            LastTickMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            view = _engine.Snapshot();
        }
        catch (Exception e)
        {
            // A booth must never stop on an error: the worst visible outcome is a reset to attract.
            Report(null, e);
            ForceReset("core error");
            return;
        }
        finally
        {
            // After these, ranks have moved: a remembered highlight could mark another player.
            foreach (var input in inputs)
            {
                if (input is StaffCommand { Cmd: StaffCommandId.ClearBoard or StaffCommandId.RemoveLastEntry })
                {
                    foreach (var target in _views)
                    {
                        (target as IRankHighlight)?.ClearHighlight();
                    }
                }
            }

            inputs.Clear();
            _spare = inputs;
        }

        _now = view.Now;
        _speech.Ticked(Wall(), _now);
        View = view;
        Stamp(events, view);

        // Anything still queued was stamped on the old clock. Cleared before dispatch so a view may
        // answer the reset with a fresh input.
        foreach (var e in events)
        {
            if (e is ResetCompleted)
            {
                _queue.Clear();
                _speech.Flush();   // a result still in the recogniser belongs to the last player
            }
            else if (e is PhaseChanged { To: Phase.Calibrate })
            {
                // Core asks for no measurement itself; a second press is PlayerInput's to handle.
                _speech.RestartCalibration();
            }
        }

        foreach (var e in events)
        {
            Dispatch(e);
        }

        foreach (var target in _views)
        {
            try
            {
                target.Refresh(view);
            }
            catch (Exception error)
            {
                Report(target, error);
            }
        }

        // Asked before the fallback updates: it still knows that a switch back was its own.
        if (view.KeyboardMode != _keyboardLogged)
        {
            _keyboardLogged = view.KeyboardMode;
            var why = _fallback.Warning;
            GD.Print(view.KeyboardMode
                ? $"Mode: keyboard ({(why == VoiceReason.None ? "staff" : "game, " + why)})"
                : $"Mode: voice ({(why == VoiceReason.None ? "staff" : "game, voice is back")})");
        }

        if (_fallback.Update(_speech.Available, view.KeyboardMode, view.Phase == Phase.Attract, _speech.Unavailable))
        {
            Send(at => new StaffCommand(at, StaffCommandId.ToggleKeyboardMode));
        }
    }

    // The squad is moving in the first tick whose positions differ from those when the order was taken.
    private void Stamp(IReadOnlyList<GameEvent> events, SessionView view)
    {
        if (_latency.AwaitingMove && view.Bots.Count == _botsAtOrder.Count)
        {
            for (var i = 0; i < view.Bots.Count; i++)
            {
                if (view.Bots[i].Position != _botsAtOrder[i].Position)
                {
                    _latency.Moved(Wall());
                    break;
                }
            }
        }

        foreach (var e in events)
        {
            if (e is OrderAccepted)
            {
                _latency.OrderAccepted(Wall());
                _botsAtOrder = view.Bots;
            }
        }
    }

    private static double Wall() => Time.GetTicksUsec() / 1e6;

    /// <summary>Hands an event to every view; also how Playback/StageFeed gets a line heard.</summary>
    public void Dispatch(GameEvent e)
    {
        foreach (var target in _views)
        {
            try
            {
                target.OnEvent(e);
            }
            catch (Exception error)
            {
                Report(target, error);
            }
        }
    }

    // Once per source and error type, or a failure inside Refresh would log 60 times a second.
    private void Report(IGameView? view, Exception e)
    {
        if (_logged.Add((view, e.GetType())))
        {
            GD.PushError($"{view?.GetType().Name ?? "Core"} failed: {e}");
        }
    }
}

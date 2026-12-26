#if DEBUG
using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using IGL.Core.Infra;
using IGL.Core.Session;
using IGL.Game.Boot;
using IGL.Game.Bridge;
using IGL.Game.Speech;

namespace IGL.Game.Dev;

/// <summary>
/// F3 (technical-doc.md 7): frame and tick times, memory, phase, seed and what the recogniser said.
/// Developer builds only; what was heard is shown on screen and never written anywhere.
/// </summary>
public sealed partial class DebugOverlay : Control, IGameView
{
    private const double RefreshSeconds = 0.25;
    private const double WindowSeconds = 5;   // percentiles cover the last five to ten seconds
    private const int Results = 5;

    private readonly Queue<string> _heard = new();
    private FrameStats _frames = new(), _lastFrames = new();
    private FrameStats _ticks = new(), _lastTicks = new();
    private readonly Label _label = new();
    private CoreHost? _host;
    private IMicMonitor? _mic;
    private IVoiceTimings _timings = new NoTimings();
    private SessionView? _view;
    private ulong _seed;
    private ulong _lastUsec;
    private double _sinceText;
    private double _window;

    private sealed class NoTimings : IVoiceTimings
    {
    }

    public void Setup(ulong seed, IMicMonitor? mic)
    {
        _seed = seed;
        _mic = mic;
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 102;
        Visible = false;
        var back = new PanelContainer { Position = new Vector2(16, 120), MouseFilter = MouseFilterEnum.Ignore };
        _label.AddThemeFontSizeOverride("font_size", 22);
        back.AddChild(_label);
        AddChild(back);
    }

    public void Bind(IGameHost host)
    {
        _host = host as CoreHost;
        _timings = host as IVoiceTimings ?? _timings;
    }

    public void OnEvent(GameEvent e)
    {
        if (e is UtteranceHeard { Utterance: var u })
        {
            _heard.Enqueue(string.Format(CultureInfo.InvariantCulture, "\"{0}\" {1:F2}{2}",
                u.RawText, u.Confidence, u.Unrecognised ? " (not understood)" : ""));
            if (_heard.Count > Results)
            {
                _heard.Dequeue();
            }
        }
        else if (e is ResetCompleted)
        {
            _seed = SeededRng.Mix(_seed);   // the engine derives the next session's seed the same way
        }
    }

    public void Refresh(SessionView view)
    {
        _view = view;
        if (_host is not null)
        {
            _ticks.Add(_host.LastTickMs);
        }
    }

    public override void _UnhandledKeyInput(Godot.InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F3 })
        {
            Visible = !Visible;
            _sinceText = RefreshSeconds;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        // Wall time, as in SoakLog: Godot caps delta, which would hide a long hitch.
        var now = Time.GetTicksUsec();
        if (_lastUsec != 0)
        {
            _frames.Add((now - _lastUsec) / 1000.0);
        }

        _lastUsec = now;
        _window += delta;
        if (_window >= WindowSeconds)
        {
            _window = 0;
            (_frames, _lastFrames) = (_lastFrames, _frames);
            (_ticks, _lastTicks) = (_lastTicks, _ticks);
            _frames.Clear();
            _ticks.Clear();
        }

        _sinceText += delta;
        if (Visible && _sinceText >= RefreshSeconds)
        {
            _sinceText = 0;
            _label.Text = Text();
        }
    }

    private string Text()
    {
        // The last full window until the current one has as much in it.
        var frames = _frames.Count >= _lastFrames.Count ? _frames : _lastFrames;
        var ticks = _ticks.Count >= _lastTicks.Count ? _ticks : _lastTicks;
        var press = _timings.LastPress;
        return string.Format(CultureInfo.InvariantCulture,
            "frame avg {0:F2} ms  p99 {1:F2} ms  max {2:F1} ms\n"
            + "tick avg {3:F3} ms  p99 {4:F3} ms\n"
            + "working set {5:F0} MB  managed {6:F1} MB  godot {7:F1} MB  gc {8}/{9}/{10}\n"
            + "phase {11}  round {12}  seed {13}\n"
            + "mic level {14}  room {15}\n"
            + "last press: final {16}  order {17}  moving {18}  reply {22}\n"
            + "release to moving: p50 {19}  p95 {20}\n"
            + "release to reply: p50 {23}  p95 {24}\n"
            + "heard:\n{21}",
            frames.Average, frames.Percentile(0.99), frames.Worst,
            ticks.Average, ticks.Percentile(0.99),
            System.Environment.WorkingSet / 1048576.0, GC.GetTotalMemory(false) / 1048576.0,
            Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576.0,
            GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2),
            _view?.Phase, (_view?.RoundIndex ?? 0) + 1, _seed,
            Db(_mic?.LevelDb), Db(_mic?.FloorDb),
            Ms(press.FinalMs), Ms(press.OrderMs), Ms(press.MoveMs),
            Ms(_timings.MovePercentile(0.5)), Ms(_timings.MovePercentile(0.95)),
            _heard.Count == 0 ? "-" : string.Join('\n', _heard),
            Ms(press.ReplyMs), Ms(_timings.ReplyPercentile(0.5)), Ms(_timings.ReplyPercentile(0.95)));
    }

    private static string Ms(double? ms) =>
        ms is double value ? value.ToString("F0", CultureInfo.InvariantCulture) + " ms" : "-";

    private static string Db(double? db) =>
        db is double value ? value.ToString("F0", CultureInfo.InvariantCulture) + " dB" : "-";
}
#endif

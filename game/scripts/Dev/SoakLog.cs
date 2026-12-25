#if DEBUG
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Game.Dev;

/// <summary>checklist.md F.2: one line per minute of sessions, frame times, memory and stuck phases.</summary>
public sealed partial class SoakLog : Node
{
    private const double Slack = 3;
    private const double SlowMs = 50;   // about three dropped frames: a player can see it

    private Balance _cfg = new();
    private string _file = "";
    private ulong _lastUsec;
    private double _minute;
    private readonly FrameStats _frameMs = new(), _tickMs = new(), _allFrames = new(), _allTicks = new();
    private Bridge.CoreHost? _host;
    private readonly int[] _gens = new int[3];
    private double _sum;
    private double _worst;
    private Phase _worstPhase;
    private double _worstInRound;
    private Phase _worstRoundPhase;
    private int _slowInRound;
    private readonly System.Diagnostics.Process _self = System.Diagnostics.Process.GetCurrentProcess();
    private double _lastCpu;
    private int _lastGc;
    private int _frames;
    private int _minutes;
    private int _sessionsAtMinute;
    private double _inPhase;
    private Phase _phase;
    private bool _flagged;
    private double _firstManaged = -1;
    private double _firstStatic;

    public int Sessions { get; private set; }

    public int Stuck { get; private set; }

    public void Setup(Balance cfg, string file)
    {
        _cfg = cfg;
        _file = file;
    }

    public void Line(string text)
    {
        GD.Print(text);
        if (_file.Length > 0)
        {
            File.AppendAllText(_file, text + System.Environment.NewLine);
        }
    }

    public void SessionDone()
    {
        // Memory settles during the first session (assets, glyphs), so growth counts from its end.
        if (++Sessions == 1)
        {
            _firstManaged = GC.GetTotalMemory(false) / 1048576.0;
            _firstStatic = Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576.0;
        }
    }

    public void Watch(Phase phase, double dt)
    {
        if (phase != _phase)
        {
            _phase = phase;
            _inPhase = 0;
            _flagged = false;
        }

        _inPhase += dt;
        if (!_flagged && _inPhase > Limit(phase) + Slack)
        {
            _flagged = true;
            Stuck++;
            Line($"STUCK in {phase} after {_inPhase:F1} s");
        }
    }

    public override void _Ready()
    {
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        // App > AutoPlayer > this; the host is AutoPlayer's sibling.
        _host = GetParent().GetParent().GetChildren().OfType<Bridge.CoreHost>().FirstOrDefault();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_host is not null)
        {
            _tickMs.Add(_host.LastTickMs);
            _allTicks.Add(_host.LastTickMs);
        }
    }

    public override void _Process(double delta)
    {
        // Sampled every frame so a slow one can be split into our own CPU time and waiting.
        var cpu = _self.TotalProcessorTime.TotalMilliseconds;
        var gc = GC.CollectionCount(0);
        var cpuUsed = cpu - _lastCpu;
        var collections = gc - _lastGc;
        _lastCpu = cpu;
        _lastGc = gc;

        // Wall time between frames: Godot caps delta, which would hide a long hitch.
        var now = Time.GetTicksUsec();
        if (_lastUsec == 0)
        {
            _lastUsec = now;
            return;
        }

        var ms = (now - _lastUsec) / 1000.0;
        _lastUsec = now;
        _frames++;
        _sum += ms;
        _frameMs.Add(ms);
        _allFrames.Add(ms);
        if (ms > _worst)
        {
            _worst = ms;
            _worstPhase = _phase;
        }

        if (_phase is Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve)
        {
            if (ms > _worstInRound)
            {
                _worstInRound = ms;
                _worstRoundPhase = _phase;
            }

            if (ms > SlowMs)
            {
                _slowInRound++;
                var viewport = GetViewport().GetViewportRid();
                Line(string.Format(CultureInfo.InvariantCulture,
                    "SLOW {0:F1} ms in {1} {2:F2} s: cpu {3:F0} ms, gc {4}, render cpu {5:F1} ms gpu {6:F1} ms",
                    ms, _phase, _inPhase, cpuUsed, collections,
                    RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport),
                    RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport)));
            }
        }
        _minute += ms / 1000;
        if (_minute >= 60)
        {
            Report();
        }
    }

    public void Report()
    {
        if (_frames == 0)
        {
            return;
        }

        var managed = GC.GetTotalMemory(false) / 1048576.0;
        var native = Performance.GetMonitor(Performance.Monitor.MemoryStatic) / 1048576.0;
        var growth = _firstManaged < 0 ? "n/a (first session not finished)"
            : string.Format(CultureInfo.InvariantCulture, "{0:F1}/{1:F1} MB", managed - _firstManaged, native - _firstStatic);
        _minutes++;
        Line(string.Format(CultureInfo.InvariantCulture,
            "MINUTE {0} ({1:F0} s): sessions +{2} total {3}; frames {4}; longest {5:F1} ms in {6}; "
            + "longest in a round {7:F1} ms in {8}, {9} over 50 ms; average {10:F2} ms; "
            + "managed {11:F1} MB; static {12:F1} MB; growth {13}; nodes {14}; stuck {15}",
            _minutes, _minute, Sessions - _sessionsAtMinute, Sessions, _frames, _worst, _worstPhase,
            _worstInRound, _worstRoundPhase, _slowInRound, _sum / _frames,
            managed, native, growth,
            (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), Stuck));
        _self.Refresh();
        Line(string.Format(CultureInfo.InvariantCulture,
            "PERF {0}: frame p99 {1:F1} ms (whole run {2:F1}); tick avg {3:F3} p99 {4:F3} worst {5:F1} ms "
            + "(whole run p99 {6:F3}); working set {7:F0} MB; gc gen0 +{8} gen1 +{9} gen2 +{10}",
            _minutes, _frameMs.Percentile(0.99), _allFrames.Percentile(0.99),
            _tickMs.Average, _tickMs.Percentile(0.99), _tickMs.Worst, _allTicks.Percentile(0.99),
            _self.WorkingSet64 / 1048576.0,
            NewCollections(0), NewCollections(1), NewCollections(2)));
        _frameMs.Clear();
        _tickMs.Clear();
        _sessionsAtMinute = Sessions;
        _minute = _sum = _worst = _worstInRound = 0;
        _frames = _slowInRound = 0;
    }

    private int NewCollections(int generation)
    {
        int now = GC.CollectionCount(generation), since = now - _gens[generation];
        _gens[generation] = now;
        return since;
    }

    private double Limit(Phase phase) => phase switch
    {
        Phase.Calibrate => _cfg.CalibrateTimeoutSeconds * 2,
        Phase.Briefing => _cfg.BriefingSeconds,
        Phase.RoundIntro => _cfg.RoundIntroSeconds,
        Phase.RoundLive => _cfg.RoundMaxSeconds,
        Phase.RoundResolve => _cfg.RoundResolveSeconds,
        Phase.Result => _cfg.ResultSeconds,
        Phase.Replay => _cfg.ReplayMaxSeconds,
        Phase.Initials => _cfg.InitialsTimeoutSeconds,
        Phase.LeaderboardShow => _cfg.LeaderboardShowSeconds,
        Phase.Reset => _cfg.ResetSeconds,
        _ => 10,   // the automatic player leaves attract within seconds
    };
}
#endif

#if DEBUG
using System;
using System.Globalization;
using System.IO;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Game.Dev;

/// <summary>checklist.md F.2: one line per minute of sessions, frame times, memory and stuck phases.</summary>
public sealed partial class SoakLog : Node
{
    private const double Slack = 3;

    private Balance _cfg = new();
    private string _file = "";
    private ulong _lastUsec;
    private double _minute;
    private double _sum;
    private double _worst;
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

    public void SessionDone() => Sessions++;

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

    public override void _Process(double delta)
    {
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
        _worst = Math.Max(_worst, ms);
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
        if (_firstManaged < 0)
        {
            _firstManaged = managed;
            _firstStatic = native;
        }

        _minutes++;
        Line(string.Format(CultureInfo.InvariantCulture,
            "MINUTE {0} ({1:F0} s): sessions +{2} total {3}; frames {4}; longest {5:F1} ms; average {6:F2} ms; "
            + "managed {7:F1} MB; static {8:F1} MB; growth {9:F1}/{10:F1} MB; nodes {11}; stuck {12}",
            _minutes, _minute, Sessions - _sessionsAtMinute, Sessions, _frames, _worst, _sum / _frames,
            managed, native, managed - _firstManaged, native - _firstStatic,
            (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount), Stuck));
        _sessionsAtMinute = Sessions;
        _minute = _sum = _worst = 0;
        _frames = 0;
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

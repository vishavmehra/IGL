using System;
using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Fx;
using IGL.Game.Stage;
using IGL.Game.Views;
using Godot;
using InputEvent = IGL.Core.Session.InputEvent;

namespace IGL.Game.Dev;

/// <summary>
/// Plays the Sky Table through scripted moments, saves a picture of each and prints the GPU time.
/// Run with "--fixed-fps 60 -- &lt;folder&gt; &lt;prefix&gt; [--lowq] [--keys] [--nohud] [--reduced] [--attackers=N]".
/// </summary>
public partial class StagePreview : Node, IGameHost
{
    private static readonly string[] Names = { "quiet", "reveal", "order", "fight", "won", "lost", "attract" };
    private static readonly double[][] Shots =
    {
        new[] { 2.0 }, new[] { 0.3 }, new[] { 0.3, 1.0 }, new[] { 0.7, 1.1 }, new[] { 1.2 }, new[] { 1.2 }, new[] { 2.5 },
    };
    private static readonly double[] Lengths = { 3.0, 1.5, 3.0, 1.2, 1.8, 1.8, 3.5 };

    private readonly List<IGameView> _views = new();
    private readonly List<BotView> _bots = new();
    private readonly List<RevealView> _reveals = new();
    private readonly List<string> _hints = new();
    private readonly ScoreSheet _score = new() { Total = 1250 };
    private readonly IReadOnlyList<ArenaPoint>?[] _walk = new IReadOnlyList<ArenaPoint>?[4];
    private readonly List<double> _gpu = new();
    private Phase _phase = Phase.RoundLive;
    private string _folder = "";
    private string _prefix = "stage";
    private bool _keys;
    private int _attackers = 3;
    private double? _hitIn = 6;
    private int _scene;
    private int _frame;
    private int _shot;

    public ArenaGraph Arena { get; } = new();

    public Balance Config { get; } = new();

    public LeaderboardData Board { get; } = new();

    public bool VoiceAvailable => true;

    public string? StorageProblem => null;

    public IReplayAudioSource? ReplayAudio => null;

    public void Send(Func<double, InputEvent> make)
    {
    }

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        _folder = args.Length > 0 ? args[0] : "";
        _prefix = args.Length > 1 ? args[1] : _prefix;
        _keys = Array.IndexOf(args, "--keys") >= 0;
        foreach (var arg in args)
        {
            if (arg.StartsWith("--attackers=", StringComparison.Ordinal))
            {
                _attackers = int.Parse(arg["--attackers=".Length..], System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        var nodes = new List<Node> { new ArenaView(), new EnemyView(), new SquadView(), new ImpactFx { ReducedMotion = Array.IndexOf(args, "--reduced") >= 0 } };
        if (Array.IndexOf(args, "--nohud") < 0)
        {
            nodes.Add(new HudView());
        }

        foreach (var node in nodes)
        {
            AddChild(node);
            var view = (IGameView)node;
            view.Bind(this);
            _views.Add(view);
        }

        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        // Measure and photograph at the full design size, whatever the desktop allows a framed window.
        DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
        DisplayServer.WindowSetPosition(Vector2I.Zero);
        DisplayServer.WindowSetSize(new Vector2I(1920, 1080));
        Setup(0);
    }

    public override async void _Process(double delta)
    {
        Walk((float)delta);
        Feed();
        _frame++;
        if (_frame > 20)
        {
            _gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(GetViewport().GetViewportRid()));
        }

        var times = Shots[_scene];
        if (_folder.Length > 0 && _shot < times.Length && _frame == (int)Math.Round(times[_shot] * 60))
        {
            var index = ++_shot;
            var name = $"{_folder}/{_prefix}_{Names[_scene]}_{index}.png";
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GD.Print($"{name}: {GetViewport().GetTexture().GetImage().SavePng(name)}");
        }

        if (_frame != (int)Math.Round(Lengths[_scene] * 60))
        {
            return;
        }

        if (_scene + 1 < Names.Length)
        {
            Setup(_scene + 1);
            return;
        }

        _gpu.Sort();
        var sum = 0.0;
        foreach (var t in _gpu)
        {
            sum += t;
        }

        GD.Print($"gpu ms: mean {sum / _gpu.Count:0.00} p99 {_gpu[_gpu.Count * 99 / 100]:0.00} draws "
                 + $"{Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} tris "
                 + $"{Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} size {GetViewport().GetTexture().GetSize()}");
        GetTree().Quit();
    }

    private void Feed()
    {
        var view = new SessionView(0, _phase, null, 1, _keys, _hitIn, _reveals, _bots,
            _score.Copy(), 0, null, null, _hints, null);
        foreach (var v in _views)
        {
            v.Refresh(view);
        }
    }

    private void Walk(float delta)
    {
        for (var i = 0; i < _bots.Count; i++)
        {
            if (_walk[i] is not { } path)
            {
                continue;
            }

            var bot = _bots[i];
            var left = 330.0 * delta;
            var at = bot.Position;
            var next = 1;
            var rest = new List<ArenaPoint> { at };
            while (next < path.Count)
            {
                var to = path[next];
                var d = Math.Sqrt(((to.X - at.X) * (to.X - at.X)) + ((to.Y - at.Y) * (to.Y - at.Y)));
                if (d > left)
                {
                    at = new ArenaPoint(at.X + ((to.X - at.X) * left / d), at.Y + ((to.Y - at.Y) * left / d));
                    break;
                }

                left -= d;
                at = to;
                next++;
            }

            rest[0] = at;
            for (var k = next; k < path.Count; k++)
            {
                rest.Add(path[k]);
            }

            _walk[i] = rest.Count > 1 ? rest : null;
            _bots[i] = bot with { Position = at, Activity = rest.Count > 1 ? BotActivity.Moving : BotActivity.Holding };
        }
    }

    private void Emit(GameEvent e)
    {
        foreach (var view in _views)
        {
            view.OnEvent(e);
        }
    }

    private void Reveal(int id, ZoneId zone, int count, bool friendly)
    {
        _reveals.Add(new RevealView(id, zone, count, friendly, 1.2));
        Emit(new RevealShown(0, new RevealInstance(new RevealEvent(0, zone, count, friendly, 1.6), id, 0, false)));
    }

    private void Squad(params ZoneId[] zones)
    {
        _bots.Clear();
        Array.Clear(_walk);
        for (var i = 0; i < zones.Length; i++)
        {
            _bots.Add(new BotView((BotId)i, Arena.Center(zones[i]), zones[i], null, BotActivity.Holding));
        }

        Feed();
    }

    private void Setup(int scene)
    {
        _scene = scene;
        _frame = 0;
        _shot = 0;
        _phase = Phase.RoundLive;
        _hitIn = 6;
        _reveals.Clear();
        Emit(new ResetCompleted(0));
        switch (scene)
        {
            case 0:
                Squad(ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE);
                break;
            case 1:
                Squad(ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE);
                Reveal(1, ZoneId.B_MAIN, 2, false);
                Reveal(2, ZoneId.TOWER, 1, false);
                Reveal(3, ZoneId.A_LONG, 1, true);
                Emit(new CallScored(0, new CallRecord(1, 0, 0.5, ZoneId.B_MAIN, 2, CallVerdict.Correct, 250)));
                break;
            case 2:
                Squad(ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE);
                Reveal(4, ZoneId.B_MAIN, 3, false);
                var plans = new List<BotPlan>();
                for (var i = 0; i < _bots.Count; i++)
                {
                    var path = Arena.Path(_bots[i].Position, Arena.Center(ZoneId.B_SITE));
                    _walk[i] = path;
                    plans.Add(new BotPlan(_bots[i].Bot, ZoneId.B_SITE, OrderId.ROTATE_B, path, 0, 4));
                }

                Emit(new OrderAccepted(0, OrderId.ROTATE_B, true, "Echo"));
                Emit(new SquadPlanChanged(0, plans));
                break;
            case 3:
            case 4:
            case 5:
                Squad(ZoneId.B_SITE, ZoneId.B_SITE, ZoneId.B_SITE, ZoneId.B_SITE);
                _phase = Phase.RoundResolve;
                _hitIn = null;
                var won = scene != 5;
                Emit(new FightResolved(0, ZoneId.B_SITE, won, 0.6, _attackers));
                if (scene != 3)
                {
                    Emit(new RoundEnded(0, 1, won, won ? 650 : 0));
                }

                break;
            default:
                _phase = Phase.Attract;
                _bots.Clear();
                break;
        }
    }
}

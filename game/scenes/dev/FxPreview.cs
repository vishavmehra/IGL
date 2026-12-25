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
using IGL.Game.Views;
using Godot;
using InputEvent = IGL.Core.Session.InputEvent;

namespace IGL.Game.Dev;

/// <summary>
/// Plays each effect over the real map views with scripted events.
/// Run with "--fixed-fps 60 -- &lt;folder&gt; [reduced]" to save shots and quit.
/// </summary>
public partial class FxPreview : Node, IGameHost
{
    private const int SceneFrames = 130;

    private static readonly string[] Names =
        { "correct", "adjacent", "wrong_friendly", "order", "fallback", "won", "lost" };

    // Seconds after the scripted event at which each scene is captured.
    private static readonly double[][] Shots =
    {
        new[] { 0.08, 0.5 }, new[] { 0.5 }, new[] { 0.4 }, new[] { 0.15, 0.4, 0.85 },
        new[] { 0.45, 0.85 }, new[] { 0.3, 0.9, 1.4 }, new[] { 0.3, 1.1 },
    };

    private readonly List<IGameView> _views = new();
    private readonly List<BotView> _bots = new();
    private readonly List<RevealView> _reveals = new();
    private readonly List<string> _hints = new();
    private readonly ScoreSheet _score = new() { Total = 1250 };
    private ImpactFx _fx = null!;
    private Phase _phase = Phase.RoundLive;
    private string _folder = "";
    private string _suffix = "";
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
        _fx = new ImpactFx { ReducedMotion = args.Length > 1 };
        _suffix = args.Length > 1 ? "_reduced" : "";
        foreach (var node in new Node[] { new ArenaView(), new EnemyView(), _fx, new SquadView(), new HudView() })
        {
            AddChild(node);
            var view = (IGameView)node;
            view.Bind(this);
            _views.Add(view);
        }

        Setup(0);
    }

    public override async void _Process(double delta)
    {
        foreach (var view in _views)
        {
            view.Refresh(new SessionView(0, _phase, null, 1, false, 4.0, _reveals, _bots,
                _score.Copy(), 0, null, null, _hints, null));
        }

        _frame++;
        var times = Shots[_scene];
        if (_folder.Length > 0 && _shot < times.Length && _frame == (int)Math.Round(times[_shot] * 60))
        {
            var index = ++_shot;
            var name = $"{_folder}/fx_{Names[_scene]}{_suffix}_{index}.png";
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            GD.Print($"{name}: {GetViewport().GetTexture().GetImage().SavePng(name)}");
        }

        if (_frame < SceneFrames)
        {
            return;
        }

        if (_scene + 1 == Names.Length && _folder.Length > 0)
        {
            // Idle and reset checks: nothing may still be processing.
            Emit(new ResetCompleted(0));
            GD.Print($"fx idle after reset: {!_fx.IsProcessing()}");
            GetTree().Quit();
            return;
        }

        Setup((_scene + 1) % Names.Length);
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
        _reveals.Add(new RevealView(id, zone, count, friendly, 1.0));
        Emit(new RevealShown(0, new RevealInstance(new RevealEvent(0, zone, count, friendly, 1.6), id, 0, false)));
    }

    private void Scored(ZoneId zone, CallVerdict verdict, int points) =>
        Emit(new CallScored(0, new CallRecord(1, 0, 0.5, zone, 2, verdict, points)));

    private void Squad(params ZoneId[] zones)
    {
        _bots.Clear();
        for (var i = 0; i < zones.Length; i++)
        {
            _bots.Add(new BotView((BotId)i, Arena.Center(zones[i]), zones[i], null, BotActivity.Holding));
        }

        foreach (var view in _views)
        {
            view.Refresh(new SessionView(0, _phase, null, 1, false, 4.0, _reveals, _bots,
                _score.Copy(), 0, null, null, _hints, null));
        }
    }

    private void Order(OrderId order, ZoneId? destination)
    {
        var plans = new List<BotPlan>();
        foreach (var bot in _bots)
        {
            var to = destination is { } zone ? Arena.Center(zone) : Arena.DefenderSpawn;
            plans.Add(new BotPlan(bot.Bot, destination, order, Arena.Path(bot.Position, to), 0, 4));
        }

        Emit(new OrderAccepted(0, order, true, "Echo"));
        Emit(new SquadPlanChanged(0, plans));
    }

    private void Setup(int scene)
    {
        _scene = scene;
        _frame = 0;
        _shot = 0;
        _phase = Phase.RoundLive;
        _reveals.Clear();
        Emit(new ResetCompleted(0));
        Squad(ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE);

        switch (scene)
        {
            case 0:
                Reveal(1, ZoneId.B_MAIN, 2, false);
                Scored(ZoneId.B_MAIN, CallVerdict.Correct, 250);
                break;
            case 1:
                Reveal(2, ZoneId.TOWER, 1, false);
                Scored(ZoneId.MID, CallVerdict.Adjacent, 80);
                break;
            case 2:
                Reveal(3, ZoneId.VENT, 1, true);
                Scored(ZoneId.VENT, CallVerdict.FriendlyFire, -150);
                Scored(ZoneId.A_LONG, CallVerdict.Wrong, -50);
                break;
            case 3:
                Reveal(4, ZoneId.B_MAIN, 3, false);
                Order(OrderId.ROTATE_B, ZoneId.B_SITE);
                break;
            case 4:
                Order(OrderId.FALL_BACK, null);
                break;
            default:
                var won = scene == 5;
                Squad(ZoneId.B_SITE, ZoneId.B_SITE, ZoneId.B_SITE, ZoneId.B_SITE);
                _phase = Phase.RoundResolve;
                Emit(new FightResolved(0, ZoneId.B_SITE, won, 0.6, 3));
                Emit(new RoundEnded(0, 1, won, won ? 650 : 0));
                break;
        }
    }
}

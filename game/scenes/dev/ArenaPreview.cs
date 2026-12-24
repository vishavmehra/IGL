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
using IGL.Game.Views;
using Godot;
using InputEvent = IGL.Core.Session.InputEvent;

namespace IGL.Game.Dev;

/// <summary>
/// Feeds the four match views fake data, one scripted scene at a time.
/// Run with "-- &lt;folder&gt;" to save a screenshot of each scene there and quit.
/// </summary>
public partial class ArenaPreview : Node, IGameHost
{
    private const int FramesPerShot = 40;
    private const int Scenes = 6;

    private readonly List<IGameView> _views = new();
    private readonly List<RevealView> _reveals = new();
    private readonly List<BotView> _bots = new();
    private readonly List<string> _hints = new();
    private readonly ScoreSheet _score = new() { Total = 1250 };
    private int _scene;
    private int _frame;
    private int _round;
    private int _delta;
    private Phase _phase;
    private double? _hitIn = 7.4;
    private bool _keyboard;
    private string _folder = "";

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
        foreach (var node in new Node[] { new ArenaView(), new SquadView(), new EnemyView(), new HudView() })
        {
            AddChild(node);
            var view = (IGameView)node;
            view.Bind(this);
            _views.Add(view);
        }

        CheckShapes();
        Setup(0);
    }

    /// <summary>Every authored reveal point must lie inside the shape drawn for its zone.</summary>
    private static void CheckShapes()
    {
        var outside = 0;
        var total = 0;
        foreach (var zone in Enum.GetValues<ZoneId>())
        {
            foreach (var p in RevealPoints.For(zone))
            {
                total++;
                if (!Geometry2D.IsPointInPolygon(new Vector2((float)p.X, (float)p.Y), ArenaLayout.Zones[(int)zone].Outline))
                {
                    outside++;
                    GD.PrintErr($"{zone}: ({p.X}, {p.Y}) is outside its shape");
                }
            }
        }

        GD.Print($"reveal points inside their zone: {total - outside}/{total}");
    }

    public override async void _Process(double delta)
    {
        foreach (var view in _views)
        {
            view.Refresh(Snapshot());
        }

        if (_folder.Length == 0)
        {
            if (++_frame % 150 == 0)
            {
                Setup(++_scene % Scenes);
            }

            return;
        }

        if (++_frame != FramesPerShot)
        {
            return;
        }

        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = $"{_folder}/arena_{_scene + 1}.png";
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"{path}: {error}");
        if (++_scene == Scenes)
        {
            GetTree().Quit();
            return;
        }

        _frame = 0;
        Setup(_scene);
    }

    private SessionView Snapshot() => new(
        0, _phase, null, _round, _keyboard, _hitIn, _reveals, _bots, _score.Copy(), _delta, null, null, _hints, null);

    private void Emit(GameEvent e)
    {
        foreach (var view in _views)
        {
            view.OnEvent(e);
        }
    }

    private void Reveal(int id, ZoneId zone, int count, bool friendly, double left)
    {
        _reveals.Add(new RevealView(id, zone, count, friendly, left));
        var source = new RevealEvent(0, zone, count, friendly, 1.6);
        Emit(new RevealShown(0, new RevealInstance(source, id, 0, false)));
    }

    private void Bot(BotId id, ArenaPoint at, ZoneId? destination, OrderId? order, BotActivity activity) =>
        _bots.Add(new BotView(id, at, destination, order, activity));

    private void Heard(string text, ZoneId? zone, int? count, CallVerdict? verdict, int points)
    {
        Emit(new UtteranceHeard(0, new ParsedUtterance(count, zone, null, text, 0.9f, verdict is null && zone is null && points < 0)));
        if (verdict is { } v)
        {
            _delta = points;
            Emit(new CallScored(0, new CallRecord(1, 0, 0.5, zone, count, v, points)));
        }
    }

    private void Say(string lineId, string speaker) => Emit(new VoiceLineRequested(0, lineId, speaker));

    private void Setup(int scene)
    {
        Emit(new ResetCompleted(0));
        Input.ActionRelease("ptt");
        _reveals.Clear();
        _bots.Clear();
        _hints.Clear();
        _keyboard = false;
        _delta = 0;
        _phase = scene == 5 ? Phase.RoundResolve : Phase.RoundLive;
        _round = scene == 3 ? 2 : scene is 0 or >= 4 ? 0 : 1;
        var spawn = Arena.DefenderSpawn;
        var a = Arena.Center(ZoneId.A_SITE);
        var b = Arena.Center(ZoneId.B_SITE);

        switch (scene)
        {
            case 0: // Opening: default positions, reveals, a correct call.
                Bot(BotId.Nova, a, ZoneId.A_SITE, null, BotActivity.Holding);
                Bot(BotId.Rook, Arena.Center(ZoneId.A_SHORT), ZoneId.A_SHORT, null, BotActivity.Holding);
                Bot(BotId.Echo, Arena.Center(ZoneId.MID), ZoneId.MID, null, BotActivity.Engaging);
                Bot(BotId.Vale, b, ZoneId.B_SITE, null, BotActivity.Holding);
                Reveal(1, ZoneId.B_MAIN, 2, false, 1.1);
                Reveal(2, ZoneId.TOWER, 1, false, 0.5);
                Reveal(3, ZoneId.VENT, 1, true, 1.4);
                Heard("two b main", ZoneId.B_MAIN, 2, CallVerdict.Correct, 250);
                Say("VL_CALL_COUNT_ROOK", "Rook");
                Say("VL_CALL_OK_NOVA", "Nova");
                _hints.Add(Strings.HintCounts);
                break;

            case 1: // Rotate: bots on the move with trails.
                var plans = new List<BotPlan>();
                var starts = new[] { a, Arena.Center(ZoneId.A_SHORT), Arena.Center(ZoneId.MID), Arena.Center(ZoneId.A_LONG) };
                for (var i = 0; i < 4; i++)
                {
                    var path = Arena.Path(starts[i], b);
                    plans.Add(new BotPlan((BotId)i, ZoneId.B_SITE, OrderId.ROTATE_B, path, 0, 4));
                    Bot((BotId)i, starts[i], ZoneId.B_SITE, OrderId.ROTATE_B, BotActivity.Moving);
                }

                Emit(new SquadPlanChanged(0, plans));
                Reveal(4, ZoneId.B_MAIN, 3, false, 1.5);
                Heard("rotate b", null, null, null, 0);
                Emit(new OrderAccepted(0, OrderId.ROTATE_B, true, "Echo"));
                Say("VL_ROTATE_B_ECHO", "Echo");
                _hitIn = 6.2;
                break;

            case 2: // Stress: everyone on one site, every label under a reveal, long texts.
                for (var i = 0; i < 4; i++)
                {
                    Bot((BotId)i, a, ZoneId.A_SITE, OrderId.ROTATE_A, BotActivity.Holding);
                }

                var id = 10;
                foreach (var zone in Enum.GetValues<ZoneId>())
                {
                    Reveal(id++, zone, 3, false, 0.8);
                }

                Heard("there are three of them on a short", ZoneId.A_SHORT, 3, CallVerdict.Adjacent, 80);
                Say("VL_FRIENDLY_ECHO", "Echo");
                Say("VL_CALL_WRONG_VALE", "Vale");
                _hints.Add(Strings.HintHoldButton);
                _hints.Add(Strings.HintGiveOrder);
                _score.Total = 12850;
                _hitIn = 2.3;
                Input.ActionPress("ptt");
                break;

            case 3: // Fall back to spawn, a late order, a friendly-fire call, keyboard mode.
                for (var i = 0; i < 4; i++)
                {
                    Bot((BotId)i, spawn, null, OrderId.FALL_BACK, BotActivity.Holding);
                }

                Reveal(20, ZoneId.A_LONG, 1, true, 1.0);
                Reveal(21, ZoneId.MID, 2, false, 1.2);
                Heard("one a long", ZoneId.A_LONG, 1, CallVerdict.FriendlyFire, -150);
                Emit(new OrderAccepted(0, OrderId.FALL_BACK, false, "Rook"));
                Say("VL_FALLBACK_ROOK", "Rook");
                _hints.Add(Strings.HintFake);
                _keyboard = true;
                _score.Total = -150;
                _hitIn = 4.0;
                break;

            case 4: // Push mid: two bots on one Core point.
                var mid = Arena.Center(ZoneId.MID);
                Bot(BotId.Nova, a, ZoneId.A_SITE, OrderId.PUSH_MID, BotActivity.Holding);
                Bot(BotId.Rook, mid, ZoneId.MID, OrderId.PUSH_MID, BotActivity.Holding);
                Bot(BotId.Echo, mid, ZoneId.MID, OrderId.PUSH_MID, BotActivity.Holding);
                Bot(BotId.Vale, b, ZoneId.B_SITE, OrderId.PUSH_MID, BotActivity.Holding);
                Reveal(30, ZoneId.MID, 1, false, 1.4);
                Emit(new UtteranceHeard(0, new ParsedUtterance(null, null, null, "[unk]", 0.2f, true)));
                Emit(new OrderAccepted(0, OrderId.PUSH_MID, true, "Echo"));
                _score.Total = 900;
                _hitIn = 8.0;
                break;

            default: // Round over.
                for (var i = 0; i < 4; i++)
                {
                    Bot((BotId)i, b, ZoneId.B_SITE, OrderId.ROTATE_B, BotActivity.Holding);
                }

                Emit(new RoundEnded(0, 0, true, 650));
                _score.Total = 1900;
                _hitIn = null;
                break;
        }
    }
}

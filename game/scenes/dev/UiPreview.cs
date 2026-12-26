using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;
using IGL.Game.Board;
using IGL.Game.Bridge;
using IGL.Game.Fx;
using IGL.Game.Views;

namespace IGL.Game.Dev;

/// <summary>
/// Developer scene: the whole interface with the longest real texts.
/// "-- &lt;folder/prefix_&gt; [only-substring] [root]" saves one picture per case and quits.
/// "root" draws into the real window, to see other aspect ratios.
/// </summary>
public sealed partial class UiPreview : Node, IGameHost
{
    private sealed record Case(string Name, SessionView State, double Wait, Action? Before = null, Action? After = null,
                               bool Full = true, bool Voice = true);

    private readonly List<Case> _cases = new();
    private readonly List<IGameView> _views = new();
    private readonly LeaderboardData _full = Full();
    private readonly LeaderboardData _empty = new();
    private LeaderboardWindow _window = null!;
    private StaffOverlay _staff = null!;
    private Viewport _canvas = null!;
    private string _prefix = "";
    private string _only = "";
    private int _index = -1;
    private double _elapsed;
    private bool _speaking;
    private bool _acted;

    public ArenaGraph Arena { get; } = new();

    public Balance Config { get; } = new();

    public LeaderboardData Board { get; private set; } = new();

    private bool _loading;

    public bool VoiceLoading => _loading;

    public bool VoiceAvailable { get; private set; } = true;

    public string? StorageProblem => null;

    public IReplayAudioSource? ReplayAudio => null;

    public void Send(Func<double, IGL.Core.Session.InputEvent> make)
    {
    }

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        _prefix = args.Length > 0 ? args[0] : "";
        _only = args.Length > 1 ? args[1] : "";
        Node parent = this;
        _canvas = GetViewport();
        if (args.Length < 3)
        {
            var sub = new SubViewport { Size = new Vector2I(1920, 1080), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(sub);
            parent = sub;
            _canvas = sub;
        }

                var voice = new IGL.Game.Audio.VoiceLinePlayer();
        parent.AddChild(voice);
        voice.Bind(this);
        _views.Add(voice);
        _staff = new StaffOverlay();
        foreach (var node in new Node[]
        {
            new ArenaView(), new EnemyView(), new SquadView(), new ImpactFx(), new HudView(), new MicMeter(), new AttractView(), new BriefingView(), new ResultView(),
            new ReplayView(), new InitialsView(), new LeaderboardShowView(), _staff,
        })
        {
            if (node is Control control)
            {
                UiFactory.FullRect(control);
            }

            parent.AddChild(node);
            var view = (IGameView)node;
            view.Bind(this);
            _views.Add(view);
        }

        _window = new LeaderboardWindow { ForceShow = true };
        AddChild(_window);
        _window.Bind(this);
        foreach (var (name, font) in new[] { ("display", ScreenKit.Heavy), ("text", ScreenKit.Bold) })
        {
            GD.Print($"{name} digit widths: 111={ScreenKit.Measure(font, "111", 100)} 000={ScreenKit.Measure(font, "000", 100)} 888={ScreenKit.Measure(font, "888", 100)}");
        }

        Build();
        if (_only.Length > 0)
        {
            _cases.RemoveAll(c => !c.Name.Contains(_only));
        }

        Next();
    }

    public override async void _Process(double delta)
    {
        if (_index < 0 || _index >= _cases.Count)
        {
            return;
        }

        Case c = _cases[_index];
        _elapsed += delta;
        double t = Time.GetTicksMsec() / 1000.0;
        HudView.MicLevel = _speaking ? Mathf.Clamp(0.15f + (0.75f * Mathf.Abs((float)(Math.Sin(t * 11) * Math.Sin((t * 2.3) + 1)))), 0, 1) : 0;
        if (!_acted && _elapsed >= c.Wait - 0.7)
        {
            _acted = true;
            c.After?.Invoke();
        }

        foreach (var view in _views)
        {
            view.Refresh(c.State);
        }

        if (_elapsed < c.Wait || _prefix.Length == 0)
        {
            if (_prefix.Length == 0 && _elapsed > c.Wait + 1)
            {
                Next();
            }

            return;
        }

        int shot = _index;
        _index = -1;
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        GD.Print(c.Name, ": ", _canvas.GetTexture().GetImage().SavePng(_prefix + c.Name + ".png"));
        if (c.Name.Contains("board"))
        {
            _window.GetTexture().GetImage().SavePng(_prefix + c.Name + "_window.png");
        }

        _index = shot;
        Next();
    }

    private void Next()
    {
        _index++;
        if (_index >= _cases.Count)
        {
            if (_prefix.Length > 0)
            {
                GetTree().Quit();
                return;
            }

            _index = 0;
        }

        Case c = _cases[_index];
        _elapsed = 0;
        _speaking = false;
        _acted = false;
        _loading = false;
        foreach (var hud in _views.OfType<HudView>())
        {
            (hud.Replaying, hud.VoicePlaying) = (false, false);
        }

        Input.ActionRelease("ptt");
        Board = c.Full ? _full : _empty;
        VoiceAvailable = c.Voice;
        foreach (var view in _views)
        {
            view.OnEvent(new ResetCompleted(0));
            view.Refresh(State(Phase.Reset));
        }

        foreach (var view in _views)
        {
            view.Refresh(c.State);
        }

        c.Before?.Invoke();
        _window.Refresh(State(Phase.RoundLive));
    }

    private void Emit(GameEvent e)
    {
        foreach (var view in _views)
        {
            view.OnEvent(e);
        }

        _window.OnEvent(e);
    }

    private void Hold()
    {
        _speaking = true;
        Input.ActionPress("ptt");
    }

    private void Heard(string text, CallVerdict? verdict, bool unrecognised = false)
    {
        Emit(new UtteranceHeard(0, new ParsedUtterance(null, null, null, text, 0.9f, unrecognised)));
        if (verdict is { } v)
        {
            Emit(new CallScored(0, new CallRecord(1, 0, 0.5, ZoneId.B_MAIN, 2, v, 250)));
        }
    }

    private void Line(string id, string speaker) => Emit(new VoiceLineRequested(0, id, speaker));

    private void Build()
    {
        var best = new CallRecord(3, 10, 0.62, ZoneId.A_SHORT, 3, CallVerdict.Correct, 342);
        var close = best with { Verdict = CallVerdict.Adjacent };
        var good = new ResultSummary(14170, Strings.Get(Strings.TitleStrat), 2, 620, 100, 87, best, 4);
        var bad = new ResultSummary(-250, Strings.Get(Strings.TitleRecruit), 0, null, 0, null, null, null);
        var sheet = new ScoreSheet { Total = 14170, CallPoints = 12370, OrderPoints = 900, RoundPoints = 900 };
        var negative = new ScoreSheet { Total = -250, CallPoints = -250 };

        _cases.Add(new("attract", State(Phase.Attract), 1.6));
        _cases.Add(new("attract_keys", State(Phase.Attract, keyboard: true), 1.6,
            Before: () => Line("VC_ROTATE_B", VoiceLines.Commander), Voice: false));
        _cases.Add(new("calibrate", State(Phase.Calibrate, 1.0), 1.0));
        _cases.Add(new("briefing", State(Phase.Briefing, 3.5), 1.8));
        _cases.Add(new("briefing_keys", State(Phase.Briefing, 3.5, keyboard: true), 1.8));
        _cases.Add(new("briefing_arriving", State(Phase.Briefing, 4.8), 0.3));
        _cases.Add(new("hud_intro", State(Phase.RoundIntro, round: 0), 1.2));
        _cases.Add(new("hud_idle", State(Phase.RoundLive, hit: 9.4, score: sheet, round: 2), 1.2,
            After: () =>
            {
                Line("VL_FRIENDLY_ECHO", "Echo");
                Line("VL_CALL_WRONG_VALE", "Vale");
            }));
        _cases.Add(new("hud_talking", State(Phase.RoundLive, hit: 6.1, score: sheet, round: 1, orders: true, hints: true), 1.8, Before: Hold));
        _cases.Add(new("hud_heard", State(Phase.RoundLive, hit: 2.4, score: sheet, round: 1, orders: true, delta: 342), 1.6,
            After: () =>
            {
                Heard("there are three of them on a short", CallVerdict.Correct);
                Emit(new OrderAccepted(0, OrderId.FALL_BACK, true, "Echo"));
            }));
        _cases.Add(new("hud_close", State(Phase.RoundLive, hit: 5, score: sheet, orders: true), 1.2,
            After: () => Heard("two b main", CallVerdict.Adjacent)));
        _cases.Add(new("hud_wrong", State(Phase.RoundLive, hit: 5, score: negative, delta: -150), 1.2,
            After: () => Heard("one a long", CallVerdict.Wrong)));
        _cases.Add(new("hud_sayagain", State(Phase.RoundLive, hit: 5), 1.2,
            After: () => Heard("", null, true)));
        _cases.Add(new("hud_keys", State(Phase.RoundLive, hit: 7, score: sheet, round: 2, keyboard: true, orders: true, hints: true), 1.2, Voice: false,
            After: () =>
            {
                Heard("three a short", CallVerdict.Correct);
                Emit(new OrderAccepted(0, OrderId.ROTATE_A, false, "Rook"));
                Line("VL_ROTATE_B_ECHO", "Echo");
            }));
        _cases.Add(new("hud_won", State(Phase.RoundResolve, score: sheet), 1.4,
            Before: () => Emit(new RoundEnded(0, 0, true, 1014))));
        _cases.Add(new("hud_lost", State(Phase.RoundResolve, score: sheet, round: 1), 1.4,
            Before: () => Emit(new RoundEnded(0, 1, false, 250))));
        _cases.Add(new("result", State(Phase.Result, 6, sheet, good), 3.2, Before: () =>
        {
            Emit(new RoundEnded(0, 0, true, 0));
            Emit(new RoundEnded(0, 1, true, 0));
            Emit(new RoundEnded(0, 2, false, 0));
        }));
        _cases.Add(new("result_line", State(Phase.Result, 6, sheet, good), 3.0, After: () => Line("VL_SESSION_END_ROOK", "Rook")));
        _cases.Add(new("result_counting", State(Phase.Result, 7, sheet, good), 0.6));
        _cases.Add(new("result_negative", State(Phase.Result, 6, negative, bad), 3.2, Voice: false));
        _cases.Add(new("replay", State(Phase.Replay, 7, sheet, good), 2.8));
        _cases.Add(new("replay_close", State(Phase.Replay, 7, sheet, good with { BestCall = close }), 2.8));
        _cases.Add(new("replay_nocall", State(Phase.Replay, 7, negative, bad), 1.6));
        _cases.Add(new("initials", State(Phase.Initials, 14, sheet, good), 1.2));
        _cases.Add(new("initials_keys", State(Phase.Initials, 4, sheet, good, keyboard: true), 1.2));
        _cases.Add(new("board", State(Phase.LeaderboardShow, 3), 1.2,
            Before: () => Emit(new LeaderboardUpdated(0, 4, 3100))));
        _cases.Add(new("board_offlist_keys", State(Phase.LeaderboardShow, 3, keyboard: true), 1.2,
            Before: () => Emit(new LeaderboardUpdated(0, 23, 1240))));
        _cases.Add(new("board_empty", State(Phase.LeaderboardShow, 3), 1.2, Full: false));
        _cases.Add(new("staff", State(Phase.Attract), 1.2, Before: _staff.ToggleStaffScreen, After: null, Voice: false));
        _cases.Add(new("attract_loading", State(Phase.Attract), 1.2, Before: () => _loading = true));
        _cases.Add(new("staff_slow", State(Phase.Attract), 1.2, Before: () =>
        {
            _staff.VoiceReason = () => Strings.Get(Strings.StaffSpeechSlow);
            _staff.ToggleStaffScreen();
        }, After: null, Voice: false));
        // Every zone with a full group, its badge and its points: none may cover another or a name.
        foreach (var (name, first, last) in new[] { ("zones_low", 0, 5), ("zones_high", 5, 9) })
        {
            var seen = new List<RevealView>();
            for (int i = first; i < last; i++)
            {
                seen.Add(new RevealView(i, (ZoneId)i, 3, false, 2));
            }

            _cases.Add(new(name, State(Phase.RoundLive, hit: 6.1, round: 1) with { Reveals = seen.ToArray() }, 1.2, After: () =>
            {
                foreach (var r in seen)
                {
                    Emit(new CallScored(0, new CallRecord(r.Id, 0, 0.5, r.Zone, 3, CallVerdict.Correct, 248)));
                }
            }));
        }

        // The fight camera at full lean: names must stay out from under the score and the clock.
        foreach (var (name, site) in new[] { ("fight_a", ZoneId.A_SITE), ("fight_b", ZoneId.B_SITE) })
        {
            _cases.Add(new(name, State(Phase.RoundLive, hit: 0.1, score: sheet, round: 2), 1.5,
                Before: () => Emit(new FightResolved(0, site, true, 0.6, 6))));
        }

        foreach (var (name, won, text) in new[] { ("late_won", true, "two b main"), ("late_lost", false, "") })
        {
            _cases.Add(new(name, State(Phase.RoundResolve, score: sheet, round: 1, orders: true), 1.8,
                Before: () => Emit(new RoundEnded(0, 0, won, 1014)),
                After: () => Heard(text, null, text.Length == 0)));
        }

        _cases.Add(new("replay_voice", State(Phase.RoundLive, hit: 6.1), 1.2, After: () =>
        {
            foreach (var hud in _views.OfType<HudView>())
            {
                (hud.Replaying, hud.VoicePlaying) = (true, true);
            }

            Heard("three mid", CallVerdict.Correct);
        }));
        // Each zone with three figures and all four pieces standing in it.
        for (int z = 0; z < 9; z++)
        {
            var zone = (ZoneId)z;
            var bots = new List<BotView>();
            for (int i = 0; i < 4; i++)
            {
                bots.Add(new BotView((BotId)i, Arena.Center(zone), zone, null, BotActivity.Holding));
            }

            var seen = new[] { new RevealView(z, zone, 3, false, 2) };
            _cases.Add(new("room_" + z, State(Phase.RoundLive, hit: 6.1, round: 1) with { Bots = bots.ToArray(), Reveals = seen }, 1.2,
                After: () => Emit(new CallScored(0, new CallRecord(seen[0].Id, 0, 0.5, zone, 3, CallVerdict.Correct, 248)))));
        }

        // Two reveals at once, a friend among them, with the key caps of keyboard mode on the names.
        var four = new List<BotView>();
        for (int i = 0; i < 4; i++)
        {
            four.Add(new BotView((BotId)i, Arena.Center(ZoneId.A_SITE), ZoneId.A_SITE, null, BotActivity.Holding));
        }

        _cases.Add(new("room_pair", State(Phase.RoundLive, hit: 6.1, round: 1, keyboard: true) with
        {
            Bots = four.ToArray(),
            Reveals = new[] { new RevealView(1, ZoneId.A_SITE, 2, true, 2), new RevealView(2, ZoneId.A_SHORT, 1, false, 2) },
        }, 1.2));
        _cases.Add(new("staff_confirm", State(Phase.Attract), 1.2, Before: _staff.RequestClear));
    }

    private SessionView State(Phase phase, double? left = null, ScoreSheet? score = null,
                                     ResultSummary? result = null, bool keyboard = false, int round = 0,
                                     double? hit = null, bool orders = false, bool hints = false, int delta = 0)
    {
        var bots = new List<BotView>();
        if (orders)
        {
            var given = new OrderId?[] { OrderId.ROTATE_A, OrderId.FALL_BACK, OrderId.PUSH_MID, null };
            for (int i = 0; i < 4; i++)
            {
                bots.Add(new BotView((BotId)i, Arena.Center(ZoneId.A_SITE + (i % 2)), ZoneId.A_SITE + (i % 2), given[i], BotActivity.Holding));
            }
        }

        string[] shown = !hints ? Array.Empty<string>()
            : keyboard ? new[] { Strings.HintCounts, Strings.HintGiveOrder }
            : new[] { Strings.HintFake, Strings.HintGiveOrder };
        return new(0, phase, left, round, keyboard, hit, Array.Empty<RevealView>(), bots,
            score ?? new ScoreSheet(), delta, null, null, shown, result);
    }

    private static LeaderboardData Full()
    {
        var data = new LeaderboardData { AllTimeBest = new AllTimeBest("WWW", 99999, "2026-12-24") };
        string[] titles = { Strings.TitleCaptain, Strings.TitleShotcaller, Strings.TitleStrat, Strings.TitleRecruit };
        string[] names = { "WMW", "MWM", "ACE", "C9F", "JBR", "NOV", "RKQ", "ECH", "VAL", "IGL", "SKY", "ZZZ" };
        for (int i = 0; i < names.Length; i++)
        {
            data.Entries.Add(new LeaderboardEntry
            {
                Initials = names[i],
                Score = i == 0 ? 99999 : 13900 - (i * 870),
                Title = Strings.Get(titles[i % titles.Length]),
                Seq = i,
            });
        }

        data.KeyboardEntries.AddRange(data.Entries.GetRange(2, 5));
        return data;
    }
}

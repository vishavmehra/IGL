using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Board;
using IGL.Game.Bridge;
using IGL.Game.Views;

namespace IGL.Game.Dev;

/// <summary>
/// Developer scene: every screen with fake data. Run with "-- &lt;folder&gt;" to save one
/// screenshot per case there and quit.
/// </summary>
public sealed partial class ScreensPreview : Node, IGameHost
{
    private sealed record Case(string Name, IGameView View, SessionView State, LeaderboardData Board,
                               bool Voice = true, GameEvent? Event = null, Action? Setup = null);

    private readonly List<Case> _cases = new();
    private readonly List<IGameView> _views = new();
    private LeaderboardWindow _window = null!;
    private IGameView _staff = null!;
    private string? _folder;
    private int _index;
    private double _elapsed;

    public ArenaGraph Arena { get; } = new();

    public Balance Config { get; } = new();

    public LeaderboardData Board { get; private set; } = new();

    public bool VoiceAvailable { get; private set; } = true;

    public string? StorageProblem => null;

    public IReplayAudioSource? ReplayAudio => null;

    public void Send(Func<double, IGL.Core.Session.InputEvent> make) => GD.Print("sent ", make(0));

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        _folder = args.Length > 0 ? args[0] : null;

        var attract = Add(new AttractView());
        var briefing = Add(new BriefingView());
        var result = Add(new ResultView());
        var replay = Add(new ReplayView { ZoneCentres = Centre });
        var initials = Add(new InitialsView());
        var board = Add(new LeaderboardShowView());
        var staff = Add(new StaffOverlay());
        _staff = staff;
        _window = new LeaderboardWindow { ForceShow = true };
        AddChild(_window);
        _window.Bind(this);

        LeaderboardData empty = new(), full = Full();
        var best = new CallRecord(3, 10, 0.62, ZoneId.B_MAIN, 2, CallVerdict.Correct, 342);
        var good = new ResultSummary(4170, Strings.Get(Strings.TitleStrat), 3, 620, 100, 87, best, null);
        var bad = new ResultSummary(-250, Strings.Get(Strings.TitleRecruit), 0, null, 0, null, null, null);
        var sheet = new ScoreSheet { Total = 4170, CallPoints = 2370, OrderPoints = 900, RoundPoints = 900 };
        var negative = new ScoreSheet { Total = -250, CallPoints = -250 };

        _cases.Add(new("01_attract_empty", attract, State(Phase.Attract), empty));
        _cases.Add(new("02_attract_full_voiceoff", attract, State(Phase.Attract), full, Voice: false));
        _cases.Add(new("03_attract_caption", attract, State(Phase.Attract), full,
            Event: new VoiceLineRequested(0, "VC_ROTATE_B", VoiceLines.Commander)));
        _cases.Add(new("04_calibrate", attract, State(Phase.Calibrate, 1.2), empty));
        _cases.Add(new("05_briefing", briefing, State(Phase.Briefing, 3.5), empty));
        _cases.Add(new("06_result", result, State(Phase.Result, 6, sheet, good), full));
        _cases.Add(new("07_result_negative", result, State(Phase.Result, 6, negative, bad), empty));
        _cases.Add(new("08_replay_call", replay, State(Phase.Replay, 7, sheet, good), full));
        _cases.Add(new("09_replay_nocall", replay, State(Phase.Replay, 7, negative, bad), empty));
        _cases.Add(new("10_initials", initials, State(Phase.Initials, 14, sheet, good), full));
        _cases.Add(new("11_board_empty", board, State(Phase.LeaderboardShow, 3), empty));
        _cases.Add(new("12_board_full", board, State(Phase.LeaderboardShow, 3), full,
            Event: new LeaderboardUpdated(0, 4, 3100)));
        _cases.Add(new("13_board_offlist_keyboard", board, State(Phase.LeaderboardShow, 3, keyboard: true), full,
            Event: new LeaderboardUpdated(0, 23, -40)));
        _cases.Add(new("14_staff", staff, State(Phase.Attract), full, Voice: false,
            Setup: () => ((StaffOverlay)staff).ToggleStaffScreen()));
        // Closes the staff screen left open above, so the confirmation is seen over a normal screen.
        _cases.Add(new("15_staff_confirm", attract, State(Phase.Attract), full,
            Setup: () => { ((StaffOverlay)staff).ToggleStaffScreen(); ((StaffOverlay)staff).RequestClear(); }));

        Show(0);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        // Long enough for the count-up, and for the replay to reach the spoken call.
        bool replayCall = _cases[_index].Name == "08_replay_call";
        if (_elapsed < (_folder is null ? 4 : replayCall ? 1.4 : 2.4))
        {
            return;
        }

        if (_folder is not null)
        {
            Save(GetViewport(), _cases[_index].Name);
            if (_cases[_index].Name == "13_board_offlist_keyboard")
            {
                Save(_window, "16_window");
            }
        }

        if (_index + 1 < _cases.Count)
        {
            Show(_index + 1);
        }
        else if (_folder is not null)
        {
            GetTree().Quit();
        }
        else
        {
            Show(0);
        }
    }

    private IGameView Add<T>(T view)
        where T : Control, IGameView
    {
        AddChild(view);
        view.Bind(this);
        _views.Add(view);
        return view;
    }

    private void Show(int index)
    {
        _index = index;
        _elapsed = 0;
        Case c = _cases[index];
        Board = c.Board;
        VoiceAvailable = c.Voice;

        // Leaving through a neutral phase resets each view's animation clock.
        SessionView hidden = State(Phase.Reset);
        foreach (IGameView view in _views)
        {
            view.Refresh(hidden);
        }

        c.View.Refresh(c.State);
        _staff.Refresh(c.State);
        c.Setup?.Invoke();
        if (c.Event is not null)
        {
            c.View.OnEvent(c.Event);
            _window.OnEvent(c.Event);
        }

        // The window shows its busiest layout: a round in progress plus a keyboard section.
        _window.Refresh(State(Phase.RoundLive));
    }

    private void Save(Viewport viewport, string name)
    {
        Error error = viewport.GetTexture().GetImage().SavePng(_folder + "/" + name + ".png");
        GD.Print(name, ": ", error);
    }

    private static SessionView State(Phase phase, double? left = null, ScoreSheet? score = null,
                                     ResultSummary? result = null, bool keyboard = false) =>
        new(0, phase, left, 1, keyboard, null, Array.Empty<RevealView>(), Array.Empty<BotView>(),
            score ?? new ScoreSheet(), 0, null, null, Array.Empty<string>(), result);

    // Copy of docs/assets.md section 6, so the preview does not depend on ArenaGraph being finished.
    private static ArenaPoint Centre(ZoneId zone) => zone switch
    {
        ZoneId.A_LONG => new(330, 250),
        ZoneId.A_SHORT => new(560, 470),
        ZoneId.A_SITE => new(380, 690),
        ZoneId.MID => new(960, 560),
        ZoneId.TOWER => new(960, 250),
        ZoneId.GARDEN => new(1290, 560),
        ZoneId.B_MAIN => new(1590, 250),
        ZoneId.B_SITE => new(1540, 690),
        _ => new(1760, 500),
    };

    private LeaderboardData Full()
    {
        var data = new LeaderboardData { AllTimeBest = new AllTimeBest("WWW", 99999, "2026-12-24") };
        string[] titles = { Strings.TitleCaptain, Strings.TitleShotcaller, Strings.TitleStrat, Strings.TitleRecruit };
        for (int i = 0; i < 12; i++)
        {
            data.Entries.Add(new LeaderboardEntry
            {
                Initials = i == 2 ? "C9F12345" : i == 3 ? "WMW" : "C9F" + i,
                Score = i == 11 ? -40 : 3900 - i * 270,
                Title = Strings.Get(titles[i % titles.Length]),
                Seq = i,
            });
        }

        data.KeyboardEntries.AddRange(data.Entries.GetRange(0, 4));
        return data;
    }
}

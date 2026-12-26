#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Bridge;

namespace IGL.Game.Dev;

/// <summary>
/// Plays whole sessions through real key events (or Send, for voice), deciding only from SessionView.
/// good: calls everything right. mixed: makes each kind of mistake. silent: never calls.
/// walk: presses once and leaves. cycle: takes them in turn. stress: good, under load.
/// </summary>
public sealed partial class AutoPlayer : Node, IGameView
{
    private const double Step = 1.0 / 60;
    private static readonly string[] Cycle = { "good", "mixed", "silent", "walk" };

    private readonly Keys _keys = new();
    private readonly Queue<(double At, Action Do)> _plan = new();
    private readonly HashSet<int> _seen = new();
    private readonly Shots _shots = new();
    private readonly SoakLog _log = new();
    private DevOptions _options = null!;
    private IGameHost _host = null!;
    private SessionView? _view;
    private Phase _phase = (Phase)(-1);
    private int _round = -1;
    private double _clock;
    private double _inPhase;
    private double _nextPress;
    private int _reveals;
    private bool _ordered;
    private bool _finished;
    private bool _checking;
    private bool _problemShown;

    private string Persona => _options.Auto == "cycle" ? Cycle[_log.Sessions % Cycle.Length]
        : Stressing ? "good" : _options.Auto;

    public void Setup(DevOptions options) => _options = options;

    public void Bind(IGameHost host)
    {
        _host = host;
        _shots.Folder = _options.Shots;
        _shots.Prefix = _options.Auto + (_options.Voice ? "_voice_" : "_");
        if (_options.Shots.Length > 0)
        {
            // A title bar would shrink the picture below 1920x1080.
            var window = GetWindow();
            window.Borderless = true;
            window.Position = DisplayServer.ScreenGetPosition(window.CurrentScreen);
            window.Size = new Vector2I(1920, 1080);
        }
        _log.Setup(host.Config, _options.Log);
        AddChild(_log);
        GetParent().AddChild(_shots);
        _log.Line($"AUTO {_options.Auto} voice={_options.Voice} board={_options.Board}");
        var saved = host.Board.Entries.Concat(host.Board.KeyboardEntries).OrderBy(x => x.Seq)
            .Select(x => x.Initials + ":" + x.Score);
        _log.Line("BOARD at start: " + string.Join(" ", saved));
    }

    public void OnEvent(GameEvent e)
    {
        HearVoice(e);
        switch (e)
        {
            case RevealShown r:
                _fakes += r.Reveal.Source.Friendly && _view?.RoundIndex == 2 ? 1 : 0;
                _shots.Request(r.Reveal.Source.Friendly ? "reveal_friendly" : "reveal_enemy", 0.25);
                break;
            case CallScored c:
                _shots.Request("call_" + c.Record.Verdict, 0.3, Numbers(c.Record.Verdict + " points " + c.Record.Points));
                break;
            case OrderAccepted o:
                _shots.Request("order_" + o.Order, 0.3, "onTime " + o.OnTime);
                _shots.Request("moving", 1.4);
                break;
            case FightResolved:
                _shots.Request("fight", 0.15, Numbers("fight"));
                break;
            case RoundEnded ended:
                _shots.Request(ended.Won ? "round_won" : "round_lost", 0.8, Numbers("round " + ended.RoundScore));
                _log.Line($"round {ended.RoundIndex + 1} {(ended.Won ? "won" : "lost")} {ended.RoundScore}");
                break;
            case HintRequested h:
                _shots.Request("hint_" + h.HintId, 0.4);
                break;
            case UtteranceHeard { Utterance.Unrecognised: true }:
                _shots.Request("say_again", 0.3);
                break;
            case SessionResult result:
                _log.Line($"result total={result.Score.Total} title={result.Title} calls={result.Score.CallsCorrect}/{result.Score.CallsTotal}");
                break;
            case LeaderboardUpdated board:
                _log.Line($"saved rank={board.Rank} score={board.Score}");
                break;
            case ResetCompleted:
                _log.SessionDone();
                _plan.Clear();
                _seen.Clear();
                _reveals = 0;
                _nextPress = 0;   // a wait set on the last screen must not hold back the next start
                _log.Line($"session {_log.Sessions} done");
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        _view = view;
        if (Stressing && !_finished)
        {
            Stress(view);   // it does the talking itself, with the button already down
        }
        else
        {
            SpeakNext(view);
        }

        CheckReplay(view);
        _clock += Step;
        _inPhase += Step;
        // Waiting in attract for the speech model, or for a dead microphone, is not being stuck.
        var waiting = view.Phase == Phase.Attract && (_host.VoiceLoading || _feed?.Dead == true);
        _log.Watch(view.Phase, waiting ? 0 : Step);
        _keys.Tick();
        if (view.Phase != _phase || view.RoundIndex != _round)
        {
            Entered(view);
        }

        var minutes = _options.Minutes;
        var sessions = _options.Sessions > 0 ? _options.Sessions : minutes > 0 ? int.MaxValue : 1;
        if (!_finished && _options.Auto is not ("check" or "voice") && (_log.Sessions >= sessions || (minutes > 0 && _clock >= minutes * 60)))
        {
            Finish();
        }

        while (_plan.Count > 0 && _plan.Peek().At <= _clock)
        {
            _plan.Dequeue().Do();
        }

        if (_options.Auto is "check" or "voice")
        {
            if (!_checking)
            {
                _checking = true;
                _ = _options.Auto == "check" ? RunChecks() : RunVoiceChecks();
            }
        }
        else if (!_finished)
        {
            Act(view);
        }
    }

    private void Entered(SessionView view)
    {
        _phase = view.Phase;
        _round = view.RoundIndex;
        _inPhase = 0;
        _ordered = false;
        _seen.Clear();
        _reveals = 0;
        var tag = "phase_" + view.Phase + (view.Phase is Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve
            ? "_" + (view.RoundIndex + 1) : "");
        _shots.Request(tag, view.Phase == Phase.Reset ? 0.4 : 1.6, Numbers(view.Phase.ToString()));
        if (view.Phase == Phase.Result && view.Result is { } r)
        {
            _log.Line($"result screen: total={r.Total} rounds={r.RoundsWon} fastest={r.FastestMs} acc={r.AccuracyPct} faster={r.FasterThanPct} calls={view.Score.CallPoints} orders={view.Score.OrderPoints} wins={view.Score.RoundPoints}");
        }
    }

    private void Act(SessionView view)
    {
        var persona = Persona;
        if (view.Phase == Phase.Attract && _inPhase > 2 && !_problemShown && _host.StorageProblem is { } problem)
        {
            ShowProblem(problem);
        }

        if (persona == "quit")
        {
            // The real staff keys, twice. A DONE line in the log afterwards means they did not quit.
            if (_inPhase > 2 && _clock >= _nextPress)
            {
                _nextPress = _clock + 60;
                _log.Line("QUIT keys sent");
                _keys.Tap(Key.Q, shift: true, ctrl: true);
                After(1, () => _keys.Tap(Key.Q, shift: true, ctrl: true));
                After(8, Finish);
            }

            return;
        }

        switch (view.Phase)
        {
            case Phase.Attract when _inPhase > (Stressing ? 0.1 : _options.Shots.Length > 0 ? 6 : 1) && _clock >= _nextPress:
                Press(5);
                break;
            case Phase.Briefing when persona == "good" && _inPhase > 2.5 && _clock >= _nextPress:
            case Phase.Result when persona == "good" && _inPhase > 4 && _clock >= _nextPress:
                Press(10);
                break;
            case Phase.RoundLive:
                Play(view, persona);
                break;
            case Phase.Initials when _inPhase > 2 && _clock >= _nextPress:
                _nextPress = _clock + 60;
                TypeInitials(persona);
                break;
        }
    }

    // Opens the staff screen once so the warning can be seen and photographed.
    private void ShowProblem(string problem)
    {
        _problemShown = true;
        _log.Line("PROBLEM " + problem);
        _nextPress = _clock + 4;
        _keys.Tap(Key.M, shift: true, ctrl: true);
        After(1, () => _shots.Request("staff_storage_problem", 0.1));
        After(2, () => _keys.Tap(Key.M, shift: true, ctrl: true));
    }

    private void Press(double cooldown)
    {
        _keys.Tap(Key.Space);
        _nextPress = _clock + cooldown;
    }

    // mixed leaves the last letters unconfirmed, so the timeout has to keep them.
    private void TypeInitials(string persona)
    {
        var keys = persona switch
        {
            "good" => new[] { Key.A, Key.C, Key.E, Key.Enter },
            "mixed" => new[] { Key.M, Key.Up, Key.Right, Key.Down },
            _ => new[] { Key.Enter },
        };
        for (var i = 0; i < keys.Length; i++)
        {
            var key = keys[i];
            After(0.4 * i, () => _keys.Tap(key));
        }

        After(1.0, () => _shots.Request("initials_typed_" + persona, 0.1));
    }

    private void Play(SessionView view, string persona)
    {
        if (persona == "walk")
        {
            return;
        }

        // Silent players press the button without speaking, which keeps them from counting as gone.
        if (persona == "silent")
        {
            if (_clock >= _nextPress)
            {
                Press(20);
            }

            return;
        }

        foreach (var reveal in view.Reveals)
        {
            if (!_seen.Add(reveal.Id))
            {
                continue;
            }

            var n = _reveals++;
            var r = reveal;
            After(0.35 + (0.1 * n), () => Answer(r, n, persona));
        }

        if (persona == "mixed" && view.RoundIndex == 2 && !_ordered && view.HitIn is < 3)
        {
            _ordered = true;
            Order(OrderId.ROTATE_A);   // deliberately late
        }
    }

    private void Answer(RevealView r, int n, string persona)
    {
        var count = Math.Min(r.Count, 3);
        if (r.Friendly)
        {
            if (persona == "good")
            {
                Order(OrderId.HOLD);
            }
            else
            {
                Call(r.Zone, count);
            }

            return;
        }

        var zone = r.Zone;
        if (persona == "mixed" && n == 1)
        {
            zone = _host.Arena.Neighbours(r.Zone)[0];
        }
        else if (persona == "mixed" && n == 2)
        {
            zone = Enum.GetValues<ZoneId>().First(z => z != r.Zone && !_host.Arena.AreAdjacent(z, r.Zone));
        }

        Call(zone, count);

        var site = _host.Arena.ApproachZones(ZoneId.A_SITE).Contains(r.Zone) ? OrderId.ROTATE_A
            : _host.Arena.ApproachZones(ZoneId.B_SITE).Contains(r.Zone) ? OrderId.ROTATE_B
            : (OrderId?)null;
        if (site is { } order && !_ordered && (persona == "good" || _view!.RoundIndex == 0))
        {
            _ordered = true;
            After(0.5, () => Order(order));
        }

        if (persona == "mixed" && _view!.RoundIndex == 1 && n == 0)
        {
            After(0.8, () => Order(OrderId.PUSH_MID));
            After(3.0, () => Order(OrderId.FALL_BACK));
            After(5.0, () => Say("banana"));
            for (var i = 0; i < 6; i++)
            {
                After(9.0 + (0.15 * i), () => Call(ZoneId.TOWER, 1));
            }
        }
    }

    public void Call(ZoneId zone, int count)
    {
        if (_view is not { Phase: Phase.RoundLive })
        {
            return;
        }

        if (!_options.Voice || _view.KeyboardMode)
        {
            _keys.Tap(Key.Key1 + (int)zone, shift: count == 2, ctrl: count >= 3);
            return;
        }

        var words = count switch { 2 => "two ", 3 => "three ", _ => "" };
        Say(words + Synonyms.ZonePhrases.First(p => p.Zone == zone).Phrase);
    }

    public void Order(OrderId order)
    {
        if (_view is not { Phase: Phase.RoundLive })
        {
            return;
        }

        if (!_options.Voice || _view.KeyboardMode)
        {
            Key[] keys = { Key.Q, Key.W, Key.E, Key.R, Key.T };
            _keys.Tap(keys[(int)order]);
            return;
        }

        Say(Synonyms.OrderPhrases.First(p => p.Order == order).Phrase);
    }

    private void Say(string text)
    {
        if (_feed is not null)
        {
            _toSay.Enqueue(text);   // one clip at a time, as one mouth does
            return;
        }

        if (!Stressing)
        {
            _keys.Tap(Key.Space, ticks: 8);   // under stress it is already held
        }

        After(0.05, () =>
        {
            _host.Send(at => new SpeechOnset(at));
            _host.Send(at => new SpeechFinal(at, at, text, 1f));
        });
    }

    private void After(double seconds, Action act)
    {
        // Kept sorted so a later-added but earlier-due action is not stuck behind a far one.
        var items = _plan.Append((At: _clock + seconds, Do: act)).OrderBy(x => x.At).ToArray();
        _plan.Clear();
        foreach (var item in items)
        {
            _plan.Enqueue(item);
        }
    }

    private string Numbers(string what) => _view is not { } v ? what
        : $"{what}: score={v.Score.Total} delta={v.LastDelta} hitIn={v.HitIn:F1} left={v.PhaseTimeLeft:F1} round={v.RoundIndex + 1} hints={string.Join(",", v.Hints)}";

    private void Finish()
    {
        _finished = true;
        _log.Report();
        if (Stressing)
        {
            StressReport();
        }

        _log.Line($"DONE sessions={_log.Sessions} stuck={_log.Stuck}");
        GetTree().CreateTimer(1.0).Timeout += () => GetTree().Quit();
    }
}
#endif

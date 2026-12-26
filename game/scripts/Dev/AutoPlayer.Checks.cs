#if DEBUG
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Board;
using IGL.Game.Boot;
using IGL.Game.Views;

namespace IGL.Game.Dev;

/// <summary>--auto=check: scripted input, staff and leftover checks, printing PASS or FAIL.</summary>
public sealed partial class AutoPlayer
{
    private int _failed;
    private int _passed;

    private PlayerInput Input_ => GetParent().GetChildren().OfType<PlayerInput>().First();

    private StaffOverlay Overlay => GetParent().GetChildren().OfType<StaffOverlay>().First();

    private SessionView V => _view!;

    private async Task RunChecks()
    {
        try
        {
            await Seconds(2);
            await Windows();
            await KeyMapping();
            await Practice();
            foreach (var phase in new[] { Phase.Calibrate, Phase.Briefing, Phase.RoundIntro, Phase.RoundLive,
                Phase.RoundResolve, Phase.Result, Phase.Replay })
            {
                await DriveTo(phase);
                await Seconds(0.3);
                await ResetAndVerify(phase);
            }

            await FocusLoss();
            await HeldIntoInitials();
            await ButtonOnlyInitials();
            await TypedInitials();
            await ArrowsAndRemove();
            await TimeoutKeepsLetters();
        }
        catch (Exception e)
        {
            _failed++;
            _log.Line("FAIL check script: " + e.Message);
        }

        _log.Line($"CHECKS passed={_passed} failed={_failed}");
        Finish();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok)
        {
            _passed++;
        }
        else
        {
            _failed++;
        }

        _log.Line($"{(ok ? "PASS" : "FAIL")} {name} {detail}");
    }

    private async Task Seconds(double seconds)
    {
        var until = _clock + seconds;
        while (_clock < until)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private async Task Until(Func<bool> done, double timeout, string what)
    {
        var until = _clock + timeout;
        while (!done())
        {
            if (_clock > until)
            {
                throw new TimeoutException($"waiting for {what} in {V.Phase}");
            }

            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private async Task Staff(Key key)
    {
        _keys.Tap(key, shift: true, ctrl: true);
        await Seconds(0.3);
    }

    private async Task DriveTo(Phase target)
    {
        var lastPress = -100.0;
        var until = _clock + 130;
        while (V.Phase != target)
        {
            var press = V.Phase switch
            {
                Phase.Attract or Phase.Result => _clock - lastPress > 1.5,
                Phase.RoundIntro or Phase.RoundLive => _clock - lastPress > 20,   // stay present
                _ => false,
            };
            if (press)
            {
                lastPress = _clock;
                _keys.Tap(Key.Space);
            }

            // A press no longer skips Briefing, so the practice is played through on the way past it.
            if (V.Phase == Phase.Briefing && target != Phase.Briefing && !V.PracticeCompleted && _clock - lastPress > 1.5)
            {
                lastPress = _clock;
                if (V.PracticeStep == PracticeStep.Call)
                {
                    Call(ZoneId.A_LONG, 1);
                }
                else
                {
                    Order(OrderId.ROTATE_A);
                }
            }

            if (_clock > until)
            {
                throw new TimeoutException($"driving to {target}, stuck in {V.Phase}");
            }

            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    // The practice by keys: each step by the player, nothing scored, the squad sent, then round 1.
    private async Task Practice()
    {
        await DriveTo(Phase.Briefing);
        await Seconds(0.5);
        Check("practice starts with one enemy", V.PracticeStep == PracticeStep.Call && V.Reveals.Count == 1, $"{V.PracticeStep} reveals={V.Reveals.Count}");
        _shots.Request("practice_call", 0.1);
        await Seconds(0.3);
        Call(ZoneId.B_MAIN, 1);
        await Seconds(0.5);
        Check("practice wrong place does not pass", V.PracticeStep == PracticeStep.Call && !V.PracticeCompleted, $"{V.PracticeStep}");
        Call(ZoneId.A_LONG, 1);
        await Until(() => V.PracticeStep == PracticeStep.Order, 4, "practice order step");
        _shots.Request("practice_order", 0.3);
        await Seconds(0.6);
        Order(OrderId.ROTATE_A);
        await Seconds(0.3);
        Check("practice order sends the squad", V.PracticeCompleted && V.Bots.Any(b => b.Order == OrderId.ROTATE_A), $"completed={V.PracticeCompleted}");
        await Until(() => V.Phase == Phase.RoundIntro, 4, "round 1");
        Check("practice scores nothing", V.Score.Total == 0 && V.Score.CallsTotal == 0 && V.PracticeStep == PracticeStep.Done, $"score={V.Score.Total}");
        await Staff(Key.R);
    }

    private async Task ResetAndVerify(Phase from)
    {
        await Staff(Key.R);
        var clean = V.Phase == Phase.Attract && V.Score.Total == 0 && V.Bots.Count == 0 && V.Reveals.Count == 0
            && V.Hints.Count == 0 && V.Result is null && V.LastUtterance is null && V.LastDelta == 0;
        Check($"staff reset from {from}", clean, $"-> {V.Phase} score={V.Score.Total} bots={V.Bots.Count}");
        _shots.Request("reset_from_" + from, 0.3);
        await Seconds(0.8);
    }

    private async Task Windows()
    {
        _keys.Tap(Key.F11);
        await Seconds(1.5);
        Check("F11 to fullscreen", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen);
        _shots.Request("fullscreen", 0.2);
        await Seconds(1);
        _keys.Tap(Key.F11);
        await Seconds(1.5);
        Check("F11 back to windowed", DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed);

        await Staff(Key.M);
        Check("Ctrl+Shift+M opens key list", Overlay.StaffOpen);
        _shots.Request("staff", 0.2);
        await Seconds(0.8);
        await Staff(Key.R);
        Check("key list closes on reset", !Overlay.StaffOpen);

        Check("board screen choice",
            LeaderboardWindow.Choose(0, 0, 2) == 1 && LeaderboardWindow.Choose(1, 0, 2) == 1
            && LeaderboardWindow.Choose(2, 0, 2) == 1 && LeaderboardWindow.Choose(1, 1, 3) == 2
            && LeaderboardWindow.Choose(3, 0, 3) == 1 && LeaderboardWindow.Choose(0, 0, 1) == 0,
            $"screens here: {DisplayServer.GetScreenCount()}");
    }

    private async Task KeyMapping()
    {
        // Three calls a round: more wrong ones than that and Core's spam lockout rightly ignores keys.
        var cases = Enum.GetValues<ZoneId>().SelectMany(z => new[] { 1, 2, 3 }.Select(n => (Zone: z, Count: n)))
            .Chunk(3);
        var bad = 0;
        foreach (var batch in cases)
        {
            await DriveTo(Phase.RoundLive);
            foreach (var (zone, count) in batch)
            {
                Call(zone, count);
                await Seconds(0.25);
                var u = V.LastUtterance;
                if (u is null || u.Zone != zone || u.Count != (count == 1 ? null : count))
                {
                    bad++;
                    _log.Line($"key {(int)zone + 1} x{count} heard {u?.Count} {u?.Zone}");
                }
            }

            await Staff(Key.R);
        }

        Check("keys 1-9 plain, Shift, Ctrl", bad == 0, $"{bad} wrong of 27");

        await DriveTo(Phase.RoundLive);
        foreach (var order in Enum.GetValues<OrderId>())
        {
            Order(order);
            await Seconds(0.4);
            Check($"order key for {order}", V.LastUtterance?.Order == order, $"got {V.LastUtterance?.Order}");
        }

        _shots.Request("after_orders", 0.1);
        await Seconds(0.5);
        await Staff(Key.R);
    }

    private async Task FocusLoss()
    {
        await DriveTo(Phase.RoundLive);
        _keys.Hold(Key.Space);
        await Seconds(0.3);
        var held = Input_.Held;
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Minimized);
        await Seconds(1.0);
        Check("button released when window loses focus", held && !Input_.Held, $"before={held} after={Input_.Held}");
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        _keys.Release(Key.Space);
        await Seconds(1.0);
        _keys.Tap(Key.Space, ticks: 20);
        await Seconds(0.1);
        var again = Input_.Held;
        await Seconds(0.6);
        Check("button works again afterwards", again && !Input_.Held);
        await Staff(Key.R);
    }

    private async Task HeldIntoInitials()
    {
        await DriveTo(Phase.Replay);
        await Until(() => V.PhaseTimeLeft is < 1, 15, "end of replay");
        _keys.Hold(Key.Space);
        await Until(() => V.Phase == Phase.Initials, 5, "initials");
        await Seconds(1.0);
        Godot.Input.ParseInputEvent(new InputEventKey
        {
            Keycode = Key.Space, PhysicalKeycode = Key.Space, Unicode = ' ', Pressed = true, Echo = true,
        });
        await Seconds(0.5);
        _shots.Request("initials_space_held", 0.1);
        await Seconds(0.5);
        Check("held Space does not submit initials", V.Phase == Phase.Initials);
        _keys.Release(Key.Space);
        await Seconds(0.3);
        Check("Space not stuck after release", !Input_.Held);
        await ResetAndVerify(Phase.Initials);
    }

    // Nothing but the talk button: hold until the letter shows, let go, tap to move on.
    private async Task ButtonOnlyInitials()
    {
        await DriveTo(Phase.Initials);
        await Seconds(0.8);
        var entry = GetParent().GetChildren().OfType<InitialsView>().First().Entry;
        var started = V.PhaseTimeLeft ?? 0;
        foreach (var (letter, slot) in "WMV".Select((c, i) => (c, i)))
        {
            _keys.Hold(Key.Space);
            if (slot == 0)
            {
                await Seconds(1.2);
                _shots.Request("initials_button_cycling", 0);
            }

            await Until(() => entry[slot] == letter, 12, "letter " + letter);
            _keys.Release(Key.Space);
            await Seconds(0.3);
            Check($"release keeps {letter} on slot {slot + 1}", entry.Cursor == slot && entry[slot] == letter,
                $"cursor={entry.Cursor} text={entry.Text}");
            _shots.Request("initials_button_slot" + (slot + 1), 0);
            await Seconds(0.3);
            _keys.Tap(Key.Space);
            await Seconds(0.3);
        }

        var used = started - (V.PhaseTimeLeft ?? 0);
        await Until(() => V.Phase == Phase.LeaderboardShow, 3, "leaderboard");
        Check("talk button alone saved WMV", Saved().EndsWith("WMV", StringComparison.Ordinal), Saved() + $" {used:F1} s");
        await ResetAndVerify(Phase.LeaderboardShow);
    }

    private string Saved() => string.Join(",", _host.Board.KeyboardEntries.OrderBy(e => e.Seq).Select(e => e.Initials));

    private async Task TypedInitials()
    {
        await DriveTo(Phase.Initials);
        await Seconds(0.8);
        foreach (var key in new[] { Key.Q, Key.W, Key.E, Key.Enter })
        {
            _keys.Tap(key);
            await Seconds(0.3);
        }

        await Until(() => V.Phase == Phase.LeaderboardShow, 3, "leaderboard");
        Check("typed letters and Enter saved", Saved().EndsWith("QWE", StringComparison.Ordinal), Saved());
        await ResetAndVerify(Phase.LeaderboardShow);
        Check("entry survives the reset", Saved().EndsWith("QWE", StringComparison.Ordinal), Saved());
    }

    private async Task ArrowsAndRemove()
    {
        await DriveTo(Phase.Initials);
        await Seconds(0.8);
        foreach (var key in new[] { Key.Up, Key.Right, Key.Down, Key.Enter })
        {
            _keys.Tap(key);
            await Seconds(0.3);
        }

        await Until(() => V.Phase == Phase.LeaderboardShow, 3, "leaderboard");
        Check("arrows and Enter saved B9", Saved().EndsWith("B9", StringComparison.Ordinal), Saved());
        var before = _host.Board.KeyboardEntries.Count;
        await Staff(Key.I);
        Check("Ctrl+Shift+I removes newest", _host.Board.KeyboardEntries.Count == before - 1
            && !Saved().Contains("B9", StringComparison.Ordinal), Saved());
        _shots.Request("leaderboard_after_remove", 0.3);
        await Until(() => V.Phase == Phase.Attract, 8, "attract after a normal session");
        Check("normal end leaves nothing behind", V.Score.Total == 0 && V.Bots.Count == 0 && V.Result is null);
    }

    private async Task TimeoutKeepsLetters()
    {
        await DriveTo(Phase.RoundIntro);
        _shots.Request("second_session_intro", 1.0, Numbers("second session"));
        Check("next session starts clean", V.Score.Total == 0 && V.Hints.Count == 0 && V.RoundIndex == 0);
        await DriveTo(Phase.Initials);
        await Seconds(0.8);
        _keys.Tap(Key.Z);
        await Seconds(0.3);
        _keys.Tap(Key.X);
        await Until(() => V.Phase == Phase.LeaderboardShow, 25, "initials timeout");
        Check("letters kept on timeout", Saved().EndsWith("ZX", StringComparison.Ordinal), Saved());

        await Staff(Key.L);
        _shots.Request("staff_confirm", 0.2);
        await Seconds(0.6);
        Check("one Ctrl+Shift+L does not clear", _host.Board.KeyboardEntries.Count > 0);
        await Staff(Key.L);
        Check("second Ctrl+Shift+L clears", _host.Board.KeyboardEntries.Count == 0);
        _shots.Request("leaderboard_cleared", 0.3);
        await Seconds(0.6);
        await Staff(Key.R);
    }
}
#endif

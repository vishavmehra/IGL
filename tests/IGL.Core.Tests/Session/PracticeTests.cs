using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Session;

/// <summary>The hands-on first call inside Briefing: it teaches, and leaves no trace on the game.</summary>
public sealed class PracticeTests
{
    private static Rig Practising()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Briefing);
        return rig;
    }

    private static List<(PracticeStep, bool)> Steps(Rig rig) =>
        rig.Log.OfType<PracticeStepDone>().Select(e => (e.Step, e.ByPlayer)).ToList();

    [Fact]
    public void One_enemy_waits_at_a_long_until_it_is_called()
    {
        var rig = Practising();
        rig.Tick(5);

        var enemy = Assert.Single(rig.View.Reveals);
        Assert.Equal((ZoneId.A_LONG, 1, false), (enemy.Zone, enemy.Count, enemy.Friendly));
        Assert.Equal(PracticeStep.Call, rig.View.PracticeStep);
        Assert.InRange(rig.View.PracticeTimeLeft!.Value, 2.4, 2.6);
        Assert.False(rig.View.PracticeCompleted);
        Assert.Equal(4, rig.View.Bots.Count);
    }

    [Theory]
    [InlineData("a long")]
    [InlineData("three a long")]
    public void Calling_the_zone_completes_the_call_and_after_a_beat_asks_for_the_order(string call)
    {
        var rig = Practising();

        var events = rig.Say(call);

        Assert.Single(events.OfType<UtteranceHeard>());
        Assert.Single(events.OfType<VoiceLineRequested>());
        Assert.Equal((PracticeStep.Call, true), (rig.View.PracticeStep, rig.View.PracticeCompleted));
        Assert.Empty(rig.View.Reveals);

        rig.Tick(rig.Cfg.PracticeBeatSeconds);
        Assert.Equal((PracticeStep.Order, false), (rig.View.PracticeStep, rig.View.PracticeCompleted));
        Assert.Equal(new[] { (PracticeStep.Call, true) }, Steps(rig));
    }

    [Fact]
    public void Ordering_rotate_a_runs_the_squad_to_a_and_starts_round_one_from_the_default_setup()
    {
        var rig = Practising();
        var start = rig.View.Bots.Select(b => (b.Position, b.Destination, b.Order)).ToArray();
        rig.Say("a long");
        rig.Tick(rig.Cfg.PracticeBeatSeconds);

        var events = rig.Say("rotate a");

        Assert.Equal(OrderId.ROTATE_A, Assert.Single(events.OfType<OrderAccepted>()).Order);
        Assert.Single(events.OfType<SquadPlanChanged>());
        Assert.All(rig.View.Bots, b => Assert.Equal(ZoneId.A_SITE, b.Destination));

        rig.Tick(rig.Cfg.PracticeBeatSeconds);
        Assert.Equal((Phase.RoundIntro, PracticeStep.Done), (rig.Phase, rig.View.PracticeStep));
        Assert.Equal(start, rig.View.Bots.Select(b => (b.Position, b.Destination, b.Order)).ToArray());
        Assert.Equal(new[] { (PracticeStep.Call, true), (PracticeStep.Order, true) }, Steps(rig));
    }

    [Fact]
    public void Both_steps_in_one_breath()
    {
        var rig = Practising();

        rig.Say("a long rotate a");
        rig.Tick(rig.Cfg.PracticeBeatSeconds);

        Assert.Equal(Phase.RoundIntro, rig.Phase);
        Assert.Equal(new[] { (PracticeStep.Call, true), (PracticeStep.Order, true) }, Steps(rig));
    }

    [Fact]
    public void An_order_given_during_the_beat_counts()
    {
        var rig = Practising();
        rig.Say("a long");

        rig.Say("rotate a");

        Assert.Equal((PracticeStep.Order, true), (rig.View.PracticeStep, rig.View.PracticeCompleted));
    }

    [Fact]
    public void Keys_work_the_same_way_and_do_not_mark_the_score_as_typed()
    {
        var rig = new Rig();
        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.DriveTo(Phase.Briefing);

        rig.Send(new KeyboardCall(rig.Now, ZoneId.A_LONG, null, null));
        rig.Send(new KeyboardCall(rig.Now, null, null, OrderId.ROTATE_A));
        rig.Tick(rig.Cfg.PracticeBeatSeconds);

        Assert.Equal(Phase.RoundIntro, rig.Phase);
        Assert.False(rig.State.KeyboardCallAccepted);
    }

    [Theory]
    [InlineData("b main")]
    [InlineData("rotate a")]
    [InlineData("rotate b")]
    [InlineData("banana")]
    public void Other_phrases_are_shown_and_do_not_advance(string phrase)
    {
        var rig = Practising();

        var events = rig.Say(phrase);

        Assert.Equal(phrase, Assert.Single(events.OfType<UtteranceHeard>()).Utterance.RawText);
        Assert.Empty(events.OfType<PracticeStepDone>());
        Assert.Empty(events.OfType<OrderAccepted>());
        Assert.Equal(phrase == "banana", events.OfType<VoiceLineRequested>().Any());   // "Say again?"
        Assert.Equal((PracticeStep.Call, false), (rig.View.PracticeStep, rig.View.PracticeCompleted));
    }

    [Fact]
    public void A_silent_player_is_moved_on_by_the_timer_without_penalty()
    {
        var rig = Practising();

        rig.Tick(rig.Cfg.PracticeCallSeconds);
        Assert.Equal((Phase.Briefing, PracticeStep.Order), (rig.Phase, rig.View.PracticeStep));
        Assert.InRange(rig.View.PracticeTimeLeft!.Value, 5.4, 5.5);
        rig.Tick(rig.Cfg.PracticeOrderSeconds);

        Assert.Equal(Phase.RoundIntro, rig.Phase);
        Assert.Equal(new[] { (PracticeStep.Call, false), (PracticeStep.Order, false) }, Steps(rig));
        Assert.Empty(rig.Log.OfType<VoiceLineRequested>());
        Assert.Equal(0, rig.View.Score.Total);
    }

    [Fact]
    public void A_success_at_the_last_moment_never_stretches_the_practice()
    {
        var rig = Practising();
        double entered = rig.Now - rig.State.TimeInPhase;

        rig.Tick(rig.Cfg.PracticeCallSeconds - 0.1);
        rig.Say("a long");
        rig.Tick(0.05);
        rig.Tick(rig.Cfg.PracticeOrderSeconds - 0.1);
        rig.Say("rotate a");
        rig.Tick(0.05);

        Assert.Equal(Phase.RoundIntro, rig.Phase);
        Assert.InRange(rig.Now - entered, 0, rig.Cfg.PracticeCallSeconds + rig.Cfg.PracticeOrderSeconds + 0.1);
    }

    [Fact]
    public void The_talk_button_does_not_skip_the_practice()
    {
        var rig = Practising();

        rig.Press();

        Assert.Equal(Phase.Briefing, rig.Phase);
    }

    [Fact]
    public void Walking_away_during_the_practice_frees_the_booth()
    {
        var rig = Practising();

        rig.RunUntil(Phase.Reset, keepAlive: false);

        Assert.InRange(rig.Now, 0, rig.Cfg.WalkAwaySeconds + 1);
        Assert.Equal(0, rig.Store.Saves);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Staff_reset_during_any_step_starts_clean(int said)
    {
        var rig = Practising();
        foreach (string phrase in new[] { "a long", "rotate a" }.Take(said))
        {
            rig.Say(phrase);
        }

        rig.Staff(StaffCommandId.Reset);
        rig.DriveTo(Phase.Briefing);

        Assert.Equal((PracticeStep.Call, false), (rig.View.PracticeStep, rig.View.PracticeCompleted));
        Assert.Single(rig.View.Reveals);
    }

    [Fact]
    public void The_practice_leaves_nothing_behind_and_the_rounds_are_the_same()
    {
        var practised = Practising();
        practised.Say("banana");
        practised.Say("two a long");
        practised.Say("rotate a");
        practised.RunUntil(Phase.RoundLive);
        var skipped = Practising();
        skipped.RunUntil(Phase.RoundLive);

        var s = practised.State;
        Assert.Equal((0, 0, 0, 0), (s.Score.Total, s.Score.CallsTotal, s.Score.Streak, s.Calls.Count));
        Assert.Equal(double.MaxValue, s.Score.FastestReaction);
        Assert.Equal((false, false, false, 0), (s.CountEverSpoken, s.OrderEverGiven, s.KeyboardCallAccepted, s.VoiceLineCursor));
        Assert.Equal((null, null, null), (s.RoundOrder, s.LastSayAgainAt, s.LastVerdict));
        Assert.Empty(s.ShownHints);
        Assert.Equal(skipped.State.Director, s.Director);
        Assert.Equal(skipped.State.CurrentRound!.Reveals, s.CurrentRound!.Reveals);
        Assert.Equal(skipped.State.CurrentRound.HitSite, s.CurrentRound.HitSite);
        Assert.Empty(practised.Log.OfType<CallScored>());
    }

    [Fact]
    public void Speech_that_began_in_the_practice_never_reaches_round_one()
    {
        var rig = Practising();
        double onset = rig.Now;
        rig.RunUntil(Phase.RoundLive);

        rig.Send(new SpeechFinal(rig.Now, onset, "a long", 0.9f));

        Assert.Empty(rig.Log.OfType<CallScored>());
    }
}

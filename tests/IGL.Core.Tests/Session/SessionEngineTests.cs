using System.Text.Json;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Session;

public sealed class SessionEngineTests
{
    private static Rig Live(Balance? cfg = null, IRngFactory? rng = null)
    {
        var rig = new Rig(cfg, rng);
        rig.DriveTo(Phase.RoundLive);
        rig.Log.Clear();
        return rig;
    }

    [Fact]
    public void Starts_in_attract_and_the_button_starts_calibration()
    {
        var rig = new Rig();
        Assert.Equal(Phase.Attract, rig.Phase);
        Assert.Null(rig.View.PhaseTimeLeft);

        var changed = Assert.IsType<PhaseChanged>(Assert.Single(rig.Press()));

        Assert.Equal((Phase.Attract, Phase.Calibrate), (changed.From, changed.To));
    }

    [Fact]
    public void Calibration_done_stores_the_floor_and_shows_the_briefing()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Briefing);

        Assert.Equal(Phase.Briefing, rig.Phase);
        Assert.Equal(-40, rig.State.NoiseFloorDb);
    }

    [Fact]
    public void Button_during_calibration_restarts_it_only_once()
    {
        var rig = new Rig();
        rig.Press();
        rig.Tick(2.0);
        rig.Press();
        Assert.True(rig.State.TimeInPhase < 0.1);

        rig.Tick(2.0);
        rig.Press();
        Assert.True(rig.State.TimeInPhase > 2.0);

        rig.Tick(0.6);
        Assert.Equal(Phase.Briefing, rig.Phase);
    }

    [Fact]
    public void Button_skips_briefing_and_result()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Briefing);
        rig.Press();
        Assert.Equal(Phase.RoundIntro, rig.Phase);

        rig.RunUntil(Phase.Result);
        rig.Tick(rig.Cfg.ResultMinSeconds);          // earlier presses are meant for round 3
        rig.Press();
        Assert.Equal(Phase.Replay, rig.Phase);
    }

    [Theory]
    [InlineData(Phase.RoundIntro)]
    [InlineData(Phase.RoundLive)]
    [InlineData(Phase.RoundResolve)]
    [InlineData(Phase.Replay)]
    [InlineData(Phase.LeaderboardShow)]
    public void Button_does_not_skip_other_phases(Phase phase)
    {
        var rig = new Rig();
        rig.DriveTo(phase);

        rig.Press();

        Assert.Equal(phase, rig.Phase);
    }

    [Fact]
    public void A_full_session_visits_every_phase_in_order_and_saves_once()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.LeaderboardShow);
        rig.RunUntil(Phase.Attract);

        var expected = new List<Phase> { Phase.Calibrate, Phase.Briefing };
        for (int round = 0; round < rig.Cfg.RoundCount; round++)
        {
            expected.AddRange(new[] { Phase.RoundIntro, Phase.RoundLive, Phase.RoundResolve });
        }

        expected.AddRange(new[]
        {
            Phase.Result, Phase.Replay, Phase.Initials, Phase.LeaderboardShow, Phase.Reset, Phase.Attract,
        });
        Assert.Equal(expected, rig.Log.OfType<PhaseChanged>().Select(e => e.To));
        Assert.Equal(new[] { 0, 1, 2 }, rig.Log.OfType<RoundEnded>().Select(e => e.RoundIndex));
        Assert.Equal(3, rig.Log.OfType<FightResolved>().Count());
        Assert.Single(rig.Log.OfType<SessionResult>());
        Assert.Single(rig.Log.OfType<LeaderboardUpdated>());
        Assert.Single(rig.Log.OfType<ResetCompleted>());
        Assert.Equal(1, rig.Store.Saves);
    }

    [Fact]
    public void Submitted_initials_reach_the_voice_board()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Initials);

        rig.Send(new InitialsSubmitted(rig.Now, "abc"));

        Assert.Equal(Phase.LeaderboardShow, rig.Phase);
        Assert.Equal("ABC", Assert.Single(rig.Store.Data.Entries).Initials);
        Assert.Equal(1, rig.View.Result!.Rank);
    }

    // NextDefaultTag takes no date, so the engine has to roll the day over before asking for one.
    [Fact]
    public void A_skipped_tag_after_midnight_does_not_count_yesterdays_plays()
    {
        var rig = new Rig();
        string prefix = rig.Cfg.SkipInitialsPrefix;
        rig.DriveTo(Phase.Initials);
        rig.Send(new InitialsSubmitted(rig.Now, ""));
        Assert.Equal(prefix + "1", Assert.Single(rig.Store.Data.Entries).Initials);
        rig.RunUntil(Phase.Attract);
        rig.DriveTo(Phase.Initials);

        rig.Day.Today = rig.Day.Today.AddDays(1);      // midnight passes while the initials are on screen
        rig.Send(new InitialsSubmitted(rig.Now, ""));

        Assert.Equal(prefix + "1", Assert.Single(rig.Store.Data.Entries).Initials);
    }

    [Fact]
    public void Keyboard_mode_scores_to_the_keyboard_board()
    {
        var rig = new Rig();
        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.DriveTo(Phase.RoundLive);
        var reveal = rig.NextReveal().Reveal;

        var events = rig.Send(new KeyboardCall(rig.Now, reveal.Source.Zone, reveal.Source.Count, null));

        Assert.Equal(CallVerdict.Correct, Assert.Single(events.OfType<CallScored>()).Record.Verdict);
        rig.RunUntil(Phase.Initials);
        rig.Send(new InitialsSubmitted(rig.Now, "KEY"));
        Assert.Single(rig.Store.Data.KeyboardEntries);
        Assert.Empty(rig.Store.Data.Entries);
        rig.RunUntil(Phase.Attract);
        Assert.True(rig.View.KeyboardMode);
    }

    [Fact]
    public void Keyboard_calls_are_ignored_outside_keyboard_mode()
    {
        var rig = Live();
        var reveal = rig.NextReveal().Reveal;

        var events = rig.Send(new KeyboardCall(rig.Now, reveal.Source.Zone, null, null));

        Assert.Empty(events.OfType<CallScored>());
    }

    [Fact]
    public void A_spoken_call_is_heard_scored_and_acknowledged()
    {
        var rig = Live();
        var reveal = rig.NextReveal().Reveal;

        var events = rig.Say(Rig.Words(reveal.Source.Zone));

        var scored = Assert.Single(events.OfType<CallScored>()).Record;
        Assert.Equal(CallVerdict.Correct, scored.Verdict);
        Assert.Single(events.OfType<UtteranceHeard>());
        Assert.Single(events.OfType<VoiceLineRequested>());
        Assert.Equal(rig.View.Score.Total, rig.View.LastDelta);
        Assert.True(rig.State.Reveals.Single(r => r.Id == reveal.Id).Called);
    }

    [Fact]
    public void Speech_before_the_rounds_is_ignored()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Briefing);

        Assert.Empty(rig.Say("mid"));
    }

    [Theory]
    [InlineData("rotate b")]
    [InlineData("two b main")]
    [InlineData("banana")]
    public void Speech_in_the_round_intro_is_shown_but_changes_nothing(string text)
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundIntro);
        var destinations = rig.View.Bots.Select(b => (b.Position, b.Destination, b.Order)).ToArray();

        var events = rig.Say(text);

        Assert.Equal(text, Assert.IsType<UtteranceHeard>(Assert.Single(events)).Utterance.RawText);
        Assert.Equal(0, rig.View.Score.Total);
        Assert.Equal(0, rig.View.Score.CallsTotal);
        Assert.Null(rig.State.RoundOrder);
        Assert.Equal(destinations, rig.View.Bots.Select(b => (b.Position, b.Destination, b.Order)));
    }

    [Fact]
    public void A_call_after_the_reveal_hid_still_counts()
    {
        var rig = Live();
        var reveal = rig.NextReveal().Reveal;
        rig.RunUntil(() => rig.Log.OfType<RevealHidden>().Any(e => e.RevealId == reveal.Id));
        Assert.DoesNotContain(rig.View.Reveals, r => r.Id == reveal.Id);

        var events = rig.Say(Rig.Words(reveal.Source.Zone));

        Assert.Equal(CallVerdict.Correct, Assert.Single(events.OfType<CallScored>()).Record.Verdict);
    }

    [Fact]
    public void Say_again_is_rate_limited()
    {
        var rig = Live();

        Assert.Single(rig.Say("banana").OfType<VoiceLineRequested>());
        Assert.Empty(rig.Say("banana").OfType<VoiceLineRequested>());

        rig.RunUntil(() => rig.Now - rig.State.LastSayAgainAt >= rig.Cfg.SayAgainCooldown);
        Assert.Single(rig.Say("banana").OfType<VoiceLineRequested>());
    }

    [Fact]
    public void Spamming_locks_the_mic_and_then_releases_it()
    {
        var rig = Live();                              // no reveal yet, so every call is NoTarget
        for (int i = 0; i <= rig.Cfg.SpamCount; i++)
        {
            rig.Say("mid");
        }

        Assert.Equal(Strings.UiSpam, Assert.Single(rig.Log.OfType<HintRequested>()).HintId);
        Assert.Contains(Strings.UiSpam, rig.View.Hints);
        Assert.Empty(rig.Say("mid"));

        double until = rig.State.Spam.LockedUntil;
        rig.RunUntil(() => rig.Now >= until);
        Assert.DoesNotContain(Strings.UiSpam, rig.View.Hints);
        Assert.NotEmpty(rig.Say("mid"));
    }

    [Fact]
    public void Orders_move_the_squad_and_are_scored_once()
    {
        var rig = Live();
        ZoneId site = rig.State.CurrentRound!.HitSite;
        string rotate = site == ZoneId.A_SITE ? "rotate a" : "rotate b";

        rig.Say(rotate);
        double first = rig.State.RoundOrderAt;
        rig.Say(rotate);
        rig.Say(rotate);
        Assert.Equal(first, rig.State.RoundOrderAt);
        Assert.Single(rig.Log.OfType<SquadPlanChanged>());
        Assert.Equal(0, rig.View.Score.OrderPoints);

        rig.RunUntil(Phase.RoundResolve);

        Assert.Equal(rig.Cfg.PtsOrderOnTime, rig.View.Score.OrderPoints);
        Assert.All(rig.View.Bots, b => Assert.Equal(site, b.Destination));
    }

    [Fact]
    public void Mercy_rerolls_a_lost_fight_once_per_session()
    {
        var rig = Live(new Balance { MercySkillThreshold = 2, RoundOnePWinFloor = 0 }, new LosingFights());
        Assert.Equal(1, rig.State.MercyRerollsLeft);

        for (int round = 0; round < 2; round++)
        {
            rig.RunUntil(Phase.RoundLive);
            rig.Say(rig.State.CurrentRound!.HitSite == ZoneId.A_SITE ? "rotate a" : "rotate b");
            rig.RunUntil(Phase.RoundResolve);
            Assert.Equal(0, rig.State.MercyRerollsLeft);
        }

        Assert.All(rig.Log.OfType<FightResolved>(), f => Assert.False(f.DefendersWon));
    }

    [Fact]
    public void Mercy_reaches_a_first_time_player_who_called_and_rotated_correctly()
    {
        var rig = Live(new Balance(), new LosingFights());
        var reveal = rig.NextReveal();
        rig.RunUntil(() => rig.Now >= reveal.Reveal.ShownAt + 2.0);       // a newcomer's slow reaction
        rig.Say(Rig.Words(reveal.Reveal.Source.Zone));
        Assert.Equal(CallVerdict.Correct, rig.View.LastVerdict);

        for (int round = 0; round < 2; round++)
        {
            rig.RunUntil(Phase.RoundLive);
            Assert.Equal(round == 0 ? 1 : 0, rig.State.MercyRerollsLeft);
            rig.Say(rig.State.CurrentRound!.HitSite == ZoneId.A_SITE ? "rotate a" : "rotate b");
            rig.RunUntil(Phase.RoundResolve);
            Assert.Equal(0, rig.State.MercyRerollsLeft);                  // one re-roll, never a second
        }
    }

    [Fact]
    public void The_fight_reports_the_attackers_it_was_decided_with()
    {
        var rig = Live();
        var round = rig.State.CurrentRound!;
        rig.RunUntil(Phase.RoundResolve);

        Assert.Equal(FightModel.CountAttackers(round, new ArenaGraph(), rig.Cfg),
            Assert.Single(rig.Log.OfType<FightResolved>()).Attackers);
    }

    [Fact]
    public void Fall_back_gives_a_retake_that_brings_the_squad_to_the_hit_site()
    {
        var rig = Live();
        ZoneId site = rig.State.CurrentRound!.HitSite;
        rig.Say("fall back");
        Assert.All(rig.View.Bots, b => Assert.Null(b.Destination));

        rig.RunUntil(Phase.RoundResolve);

        int attackers = FightModel.CountAttackers(rig.State.CurrentRound!, new ArenaGraph(), rig.Cfg);
        double expected = Math.Clamp(
            rig.Cfg.FightBase + rig.Cfg.FightPerBodyDiff * (4 - attackers) - rig.Cfg.FightRetakePenalty,
            rig.Cfg.PWinMin, rig.Cfg.PWinMax);
        Assert.Equal(expected, Assert.Single(rig.Log.OfType<FightResolved>()).PWin, 9);
        Assert.All(rig.View.Bots, b => Assert.Equal(site, b.Destination));
        Assert.Equal(2, rig.Log.OfType<SquadPlanChanged>().Count());
        Assert.Equal(0, rig.View.Score.OrderPoints);
    }

    [Theory]
    [InlineData(Phase.RoundIntro)]
    [InlineData(Phase.RoundLive)]
    [InlineData(Phase.RoundResolve)]
    public void Walking_away_mid_round_resets_without_saving(Phase phase)
    {
        var rig = new Rig(new Balance { WalkAwaySeconds = 12 });
        rig.DriveTo(phase);

        rig.RunUntil(Phase.Reset, keepAlive: false);
        rig.RunUntil(Phase.Attract, keepAlive: false);

        Assert.Single(rig.Log.OfType<ResetCompleted>());
        Assert.Equal(0, rig.Store.Saves);
    }

    [Fact]
    public void Open_mic_noise_does_not_hold_off_walk_away_but_asks_for_the_button()
    {
        var rig = Live();
        rig.Send(new SpeechOnset(rig.Now));
        rig.Send(new SpeechOnset(rig.Now));
        Assert.Contains(Strings.HintHoldButton, rig.View.Hints);

        double last = rig.State.LastInputTime;
        rig.Send(new SpeechOnset(rig.Now));
        Assert.Equal(last, rig.State.LastInputTime);
    }

    [Fact]
    public void The_session_cap_ends_a_session()
    {
        var rig = new Rig(new Balance { MaxSessionSeconds = 20 });
        rig.DriveTo(Phase.RoundLive);

        rig.RunUntil(Phase.Attract);

        Assert.DoesNotContain(rig.Log.OfType<PhaseChanged>(), e => e.To == Phase.Result);
    }

    [Fact]
    public void Inputs_in_one_tick_are_handled_by_timestamp_and_events_keep_the_fixed_order()
    {
        var rig = Live();
        var reveal = rig.NextReveal().Reveal;

        var events = rig.Send(
            new SpeechFinal(rig.Now, rig.Now, "rotate a", 0.9f),
            new SpeechFinal(rig.Now - 0.01, rig.Now - 0.01, Rig.Words(reveal.Source.Zone), 0.9f));

        Assert.Equal(
            new[] { typeof(UtteranceHeard), typeof(UtteranceHeard), typeof(CallScored), typeof(OrderAccepted),
                    typeof(SquadPlanChanged), typeof(VoiceLineRequested), typeof(VoiceLineRequested) },
            events.Select(e => e.GetType()));
        Assert.Equal("rotate a", ((UtteranceHeard)events[1]).Utterance.RawText);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(double.NaN)]
    public void A_bad_dt_does_not_move_time(double dt)
    {
        var rig = Live();
        double before = rig.Now;

        rig.Tick(dt);

        Assert.Equal(before, rig.Now);
    }

    [Fact]
    public void A_huge_dt_plays_the_round_out_in_order()
    {
        var rig = Live(new Balance { WalkAwaySeconds = 1000, MaxSessionSeconds = 1000 });

        rig.Tick(100);

        Assert.Equal(Phase.RoundResolve, rig.Phase);
        Assert.Equal(rig.State.CurrentRound!.Reveals.Count, rig.Log.OfType<RevealShown>().Count());
        Assert.Equal(rig.Log.OfType<RevealShown>().Count(), rig.Log.OfType<RevealHidden>().Count());
        Assert.Single(rig.Log.OfType<FightResolved>());
    }

    [Fact]
    public void Force_reset_reports_on_the_next_tick_and_drops_that_ticks_inputs()
    {
        var rig = Live();

        rig.Engine.ForceReset("test");
        Assert.Equal(Phase.Attract, rig.Phase);
        Assert.Equal(0, rig.Now);

        var events = rig.Send(new ButtonPressed(12));

        Assert.Equal(new[] { typeof(PhaseChanged), typeof(ResetCompleted) }, events.Select(e => e.GetType()));
        Assert.All(events, e => Assert.Equal(0, e.At));
        Assert.Equal(Phase.Attract, rig.Phase);
    }

    [Fact]
    public void Snapshot_and_events_do_not_expose_live_state()
    {
        var rig = Live();
        var reveal = rig.NextReveal().Reveal;
        rig.Say(Rig.Words(reveal.Source.Zone));
        int total = rig.View.Score.Total;

        rig.View.Score.Total = -999;

        Assert.Equal(total, rig.View.Score.Total);
        rig.RunUntil(Phase.Result);
        var result = rig.Log.OfType<SessionResult>().Single();
        result.Score.Total = -999;
        Assert.NotEqual(-999, rig.View.Score.Total);
    }

    [Fact]
    public void Staff_can_clear_and_trim_the_board()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Initials);
        rig.Send(new InitialsSubmitted(rig.Now, "ABC"));

        rig.Staff(StaffCommandId.RemoveLastEntry);
        Assert.Empty(rig.Store.Data.Entries);

        rig.Staff(StaffCommandId.ClearBoard);
        Assert.Equal(3, rig.Store.Saves);
    }

    [Fact]
    public void Same_seed_and_inputs_give_the_same_events()
    {
        static string Play()
        {
            var rig = Live();
            rig.Say(Rig.Words(rig.NextReveal().Reveal.Source.Zone));
            rig.Say("rotate b");
            rig.RunUntil(Phase.Attract);
            var options = new JsonSerializerOptions { IncludeFields = true };
            return string.Join('\n', rig.Log.Select(e => e.GetType().Name + JsonSerializer.Serialize((object)e, options)));
        }

        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void Grammar_is_the_voice_grammar()
    {
        Assert.Equal(Grammar.Json(), new Rig().Engine.GrammarJson());
    }

    /// <summary>Round generation stays seeded; only the fight roll is forced to lose.</summary>
    private sealed class LosingFights : IRngFactory, IRng
    {
        private ulong _seed;

        public IRng Create(ulong seed)
        {
            _seed = seed;
            return this;
        }

        public double NextDouble() => 0.999;

        public int Next(int max) => max - 1;

        public IRng Fork(ulong salt) => new SeededRng(_seed).Fork(salt);
    }
}

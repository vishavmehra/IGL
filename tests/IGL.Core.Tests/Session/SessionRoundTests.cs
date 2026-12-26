using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

/// <summary>Orders, fake reads and hints inside a live round.</summary>
public sealed class SessionRoundTests
{
    private static string Rotate(Rig rig) =>
        rig.State.CurrentRound!.HitSite == ZoneId.A_SITE ? "rotate a" : "rotate b";

    [Theory]
    [InlineData("[unk]", true)]
    [InlineData("rotate b", false)]
    public void Speech_that_ends_after_the_hit_is_shown_but_never_scored(string text, bool unrecognised)
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        double onset = rig.Now;
        rig.RunUntil(Phase.RoundResolve);
        int total = rig.View.Score.Total;

        var events = rig.Send(new SpeechFinal(onset, rig.Now, text, 0.9f));

        Assert.Equal(unrecognised, Assert.Single(events.OfType<UtteranceHeard>()).Utterance.Unrecognised);
        Assert.Empty(events.OfType<CallScored>());
        Assert.Empty(events.OfType<OrderAccepted>());
        Assert.Equal(total, rig.View.Score.Total);
    }

    [Fact]
    public void An_old_input_stamp_does_not_make_bots_skip_forward()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        rig.RunUntil(() => rig.State.TimeInPhase > 4);
        double now = rig.Now;

        var events = rig.Send(new SpeechFinal(now - 3, now - 3, "rotate b", 0.9f));

        var plans = Assert.Single(events.OfType<SquadPlanChanged>()).Plans;
        Assert.All(plans.Where(p => p.Path.Count > 1), p => Assert.Equal(now + rig.Cfg.OrderReactSeconds, p.DepartAt, 9));
        Assert.Equal(now, rig.State.RoundOrderAt, 9);
    }

    [Fact]
    public void A_late_correct_order_gets_the_late_line_and_late_points()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        rig.RunUntil(() => rig.View.HitIn < rig.Cfg.RotationSeconds - 1);

        var events = rig.Say(Rotate(rig));

        Assert.False(Assert.Single(events.OfType<OrderAccepted>()).OnTime);
        Assert.Equal("VL_LATE_VALE", Assert.Single(events.OfType<VoiceLineRequested>()).LineId);
        rig.RunUntil(Phase.RoundResolve);
        Assert.Equal(rig.Cfg.PtsOrderLate, rig.View.Score.OrderPoints);
    }

    [Fact]
    public void Holding_on_a_friendly_is_rewarded_once()
    {
        var rig = new Rig(new Balance { FakePMin = 1, FakePMax = 1 });
        rig.DriveTo(Phase.RoundIntro);
        rig.RunUntil(() => rig.Phase == Phase.RoundLive && rig.View.RoundIndex == 2);
        Assert.Contains(rig.Log.OfType<HintRequested>(), h => h.HintId == Strings.HintFake);
        int before = rig.View.Score.OrderPoints;
        rig.NextReveal(friendly: true);

        rig.Say("hold");
        rig.Say("hold");

        Assert.Equal(before + rig.Cfg.PtsReadFake, rig.View.Score.OrderPoints);
    }

    [Fact]
    public void A_silent_first_round_gets_each_hint_once()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);

        rig.RunUntil(Phase.RoundResolve);
        rig.RunUntil(Phase.RoundLive);

        Assert.Equal(
            new[] { Strings.HintSayZone, Strings.HintSayZone, Strings.HintGiveOrder, Strings.HintCounts },
            rig.Log.OfType<HintRequested>().Select(h => h.HintId));
        Assert.Empty(rig.View.Hints);                  // the counts hint hides when round 2 starts
    }

    /// <summary>testing.md: the Director may learn from every call, but a round keeps the script it started with.</summary>
    [Fact]
    public void Difficulty_never_changes_during_a_reveal_or_within_a_round()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundIntro);
        int learnedWhileVisible = 0;

        for (int round = 0; round < rig.Cfg.RoundCount; round++)
        {
            rig.RunUntil(Phase.RoundIntro);
            RoundScript script = rig.State.CurrentRound!;
            RevealEvent[] atStart = script.Reveals.ToArray();
            rig.RunUntil(Phase.RoundLive);
            var due = new Dictionary<int, double>();

            rig.RunUntil(() =>
            {
                Assert.Same(script, rig.State.CurrentRound);
                Assert.Equal(atStart, script.Reveals);
                foreach (var reveal in rig.State.Reveals.Where(r => r.HiddenAt > rig.Now).ToArray())
                {
                    if (due.TryAdd(reveal.Id, reveal.HiddenAt))
                    {
                        double skill = rig.State.Director.SkillEstimate;
                        rig.Say(Rig.Words(reveal.Source.Zone));
                        learnedWhileVisible += rig.State.Director.SkillEstimate != skill ? 1 : 0;
                    }

                    Assert.Equal(due[reveal.Id], reveal.HiddenAt);
                }

                return rig.Phase != Phase.RoundLive;
            });
        }

        Assert.True(learnedWhileVisible > 3, "the Director never moved, so the test showed nothing");
    }
}

using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Session;
using IGL.Core.Tests.Session;

namespace IGL.Core.Tests.Contracts;

/// <summary>Protected contract (testing.md 2, architecture.md 7): the order of events inside one tick.</summary>
public sealed class EventOrderTests
{
    /// <summary>One very long frame makes every stage of the tick fire at once.</summary>
    [Fact]
    public void Reveals_then_speech_then_orders_then_fight_then_round_end()
    {
        var rig = InRoundOne();

        var events = LongFrame(rig, 60);

        Assert.Equal(
            new[]
            {
                nameof(RevealShown), nameof(RevealHidden), nameof(UtteranceHeard), nameof(CallScored),
                nameof(OrderAccepted), nameof(SquadPlanChanged), nameof(VoiceLineRequested),
                nameof(FightResolved), nameof(VoiceLineRequested), nameof(RoundEnded), nameof(PhaseChanged),
            },
            Stages(events));
    }

    [Fact]
    public void Session_end_comes_after_round_end()
    {
        var rig = InRoundOne();

        var events = LongFrame(rig, rig.Cfg.MaxSessionSeconds);

        var changes = events.OfType<PhaseChanged>().Select(c => c.To);
        Assert.Equal(new[] { Phase.RoundResolve, Phase.Reset }, changes);
        Assert.Equal(new[] { nameof(RoundEnded), nameof(PhaseChanged) }, Stages(events).TakeLast(2));
    }

    [Fact]
    public void Phase_timers_run_before_reveals()
    {
        var rig = new Rig(new Balance { FirstRevealAt = 0 });
        rig.DriveTo(Phase.RoundIntro);

        var events = rig.Tick(rig.Cfg.RoundIntroSeconds);

        Assert.Equal(new[] { nameof(PhaseChanged), nameof(RevealShown) }, Stages(events));
    }

    [Fact]
    public void Hints_come_after_the_scoring_of_the_same_tick()
    {
        var rig = InRoundOne();
        double elapsed = rig.Now - rig.State.RoundStartedAt;
        double hintAt = rig.State.CurrentRound!.HitAt - rig.Cfg.HintGiveOrderLead;
        RevealEvent first = rig.State.CurrentRound.Reveals[0];

        var events = rig.Tick(hintAt + 0.1 - elapsed, new SpeechFinal(
            rig.Now, rig.State.RoundStartedAt + first.At + 0.1, Rig.Words(first.Zone), 0.9f));

        var names = events.Select(e => e.GetType().Name).ToList();
        Assert.True(names.IndexOf(nameof(CallScored)) >= 0);
        Assert.Equal(nameof(HintRequested), names[^1]);
    }

    [Fact]
    public void Inputs_are_handled_in_stamp_order_not_queue_order()
    {
        var rig = InRoundOne();

        var events = rig.Send(
            new SpeechFinal(rig.Now + 0.02, rig.Now, "mid", 0.9f),
            new SpeechFinal(rig.Now + 0.01, rig.Now, "vent", 0.9f));

        Assert.Equal(new ZoneId?[] { ZoneId.VENT, ZoneId.MID },
            events.OfType<UtteranceHeard>().Select(h => h.Utterance.Zone));
    }

    /// <summary>Holds on random play too. Events that can belong to several stages are left out.</summary>
    [Fact]
    public void Random_sessions_never_emit_out_of_order()
    {
        int fights = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var rig = new Rig(seed: (ulong)seed);
            var player = new RandomPlayer(seed);
            for (int i = 0; i < 1500; i++)
            {
                var events = rig.Tick(player.Step(), player.Inputs(rig.Now));
                var ranks = events.Select(Rank).Where(r => r > 0).ToList();
                Assert.True(ranks.SequenceEqual(ranks.Order()), $"seed {seed} tick {i}: {string.Join(",", Stages(events))}");
                if (events.OfType<ResetCompleted>().Any())
                {
                    Assert.IsType<ResetCompleted>(events[^1]);
                }

                fights += events.OfType<FightResolved>().Count();
            }
        }

        Assert.True(fights > 10, $"only {fights} fights: the random player no longer reaches the rounds");
    }

    private static int Rank(GameEvent e) => e switch
    {
        RevealShown or RevealHidden => 1,
        UtteranceHeard => 2,
        CallScored => 3,
        OrderAccepted => 4,
        SquadPlanChanged => 5,
        FightResolved => 6,
        RoundEnded => 7,
        _ => 0,
    };

    private static Rig InRoundOne()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        return rig;
    }

    /// <summary>A frame of dt seconds carrying a correct call on the first reveal and an order.</summary>
    private static IReadOnlyList<GameEvent> LongFrame(Rig rig, double dt)
    {
        RevealEvent first = rig.State.CurrentRound!.Reveals[0];
        double onset = rig.State.RoundStartedAt + first.At + 0.1;
        return rig.Tick(
            dt,
            new SpeechFinal(rig.Now, onset, Rig.Words(first.Zone), 0.9f),
            new SpeechFinal(rig.Now, onset, "rotate a", 0.9f));
    }

    private static List<string> Stages(IEnumerable<GameEvent> events)
    {
        var names = new List<string>();
        foreach (GameEvent e in events)
        {
            if (names.Count == 0 || names[^1] != e.GetType().Name)
            {
                names.Add(e.GetType().Name);
            }
        }

        return names;
    }
}

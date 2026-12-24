using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Core.Tests.Session;

namespace IGL.Core.Tests.Contracts;

/// <summary>Protected contract (testing.md 2): the worst scripted session takes at most 150 s.</summary>
public sealed class SessionLengthTests
{
    private const double Limit = 150;

    /// <summary>The slowest legal player: every timeout runs out and every round lasts the longest allowed.</summary>
    [Fact]
    public void The_slowest_player_finishes_inside_the_limit_with_the_score_saved()
    {
        var longRounds = new Balance { HitDelayAfterLastRevealMin = 100, HitDelayAfterLastRevealMax = 100 };
        for (ulong seed = 0; seed < 8; seed++)
        {
            var rig = new Rig(longRounds, seed: seed);
            rig.Press();
            rig.RunUntil(() => rig.Now > rig.Cfg.CalibrateTimeoutSeconds - 0.1);
            rig.Press();                                       // the one allowed calibration restart

            double end = 0;                                    // the clock restarts at Attract
            rig.RunUntil(() => (end = Math.Max(end, rig.Now)) > 0 && rig.Phase == Phase.Attract);

            Assert.InRange(end + Rig.Step, 140, Limit);               // below 140 the script is no longer worst case
            Assert.Equal(1, rig.Store.Saves);
        }
    }

    /// <summary>Balance mistakes must not trap a booth: the engine cuts the session itself.</summary>
    [Theory]
    [InlineData(0.016)]
    [InlineData(0.05)]
    [InlineData(1.0)]
    public void A_stretched_phase_is_cut_at_the_limit(double dt)
    {
        var rig = new Rig(new Balance { InitialsTimeoutSeconds = 100_000 });
        rig.DriveTo(Phase.Initials);

        while (rig.Phase == Phase.Initials)
        {
            rig.Tick(dt);
        }

        Assert.Equal(Phase.Reset, rig.Phase);
        Assert.InRange(rig.Now - rig.State.SessionStartedAt, Limit, Limit + dt + 0.001);
    }

    [Fact]
    public void Constant_input_cannot_stretch_a_session()
    {
        for (int seed = 0; seed < 15; seed++)
        {
            var rig = new Rig(seed: (ulong)seed);
            var player = new RandomPlayer(seed);
            for (int i = 0; i < 2000; i++)
            {
                rig.Tick(player.Step(), player.Inputs(rig.Now));
                if (rig.Phase is not (Phase.Attract or Phase.Reset))
                {
                    Assert.True(rig.Now - rig.State.SessionStartedAt < Limit, $"seed {seed} tick {i}");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(ResetContractTests.AllPhases), MemberType = typeof(ResetContractTests))]
    public void A_player_who_walks_away_in_any_phase_leaves_the_booth_free(Phase phase)
    {
        var rig = new Rig();
        rig.DriveTo(phase);
        double left = rig.Now;

        double end = left;                                     // the clock restarts at Attract
        rig.RunUntil(() => (end = Math.Max(end, rig.Now)) >= 0 && rig.Phase == Phase.Attract, keepAlive: false);
        double took = end - left;

        Assert.True(took <= Limit, $"took {took}");
        if (phase is Phase.Calibrate or Phase.Briefing or Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve)
        {
            Assert.True(took <= rig.Cfg.WalkAwaySeconds + rig.Cfg.ResetSeconds + 1, $"took {took}");
            Assert.Equal(0, rig.Store.Saves);                  // an abandoned game is not a result
        }
    }
}

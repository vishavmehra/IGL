using IGL.Core.Session;
using IGL.Core.Tests.Session;

namespace IGL.Core.Tests.Contracts;

/// <summary>Awkward frame times and inputs: a booth has nobody to restart a stuck game.</summary>
public sealed class RobustnessTests
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(-5.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void A_broken_frame_time_does_not_move_the_clock(double dt)
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        double now = rig.Now;

        rig.Tick(dt);

        Assert.Equal(now, rig.Now);
        Assert.Equal(Phase.RoundLive, rig.Phase);
    }

    [Theory]
    [MemberData(nameof(ResetContractTests.AllPhases), MemberType = typeof(ResetContractTests))]
    public void An_enormous_frame_in_any_phase_still_ends_at_attract(Phase phase)
    {
        var rig = new Rig();
        rig.DriveTo(phase);

        for (int i = 0; i < 12 && (i == 0 || rig.Phase != Phase.Attract); i++)
        {
            rig.Tick(1e9);
        }

        Assert.Equal(Phase.Attract, rig.Phase);
    }

    [Fact]
    public void Random_input_never_breaks_the_view()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var rig = new Rig(seed: (ulong)seed);
            var player = new RandomPlayer(seed);
            for (int i = 0; i < 1500; i++)
            {
                rig.Tick(player.Step(), player.Inputs(rig.Now));
                SessionView view = rig.View;
                string where = $"seed {seed} tick {i}";

                Assert.True(double.IsFinite(view.Now), where);
                Assert.InRange(view.RoundIndex, 0, rig.Cfg.RoundCount - 1);
                Assert.True(view.PhaseTimeLeft is null or >= 0, where);
                Assert.True(view.HitIn is null or >= 0, where);
                Assert.False(double.IsNaN(view.Score.FastestReaction), where);
                Assert.All(view.Bots, b => Assert.True(double.IsFinite(b.Position.X + b.Position.Y), where));
                Assert.All(view.Reveals, r => Assert.True(r.TimeLeft > 0, where));
            }
        }
    }
}

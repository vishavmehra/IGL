using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

public sealed class PhaseTimeoutTests
{
    [Theory]
    [InlineData(Phase.Calibrate, Phase.Briefing)]
    [InlineData(Phase.Briefing, Phase.RoundIntro)]
    [InlineData(Phase.RoundIntro, Phase.RoundLive)]
    [InlineData(Phase.RoundLive, Phase.RoundResolve)]
    [InlineData(Phase.RoundResolve, Phase.RoundIntro)]
    [InlineData(Phase.Result, Phase.Replay)]
    [InlineData(Phase.Replay, Phase.Initials)]
    [InlineData(Phase.Initials, Phase.LeaderboardShow)]
    [InlineData(Phase.LeaderboardShow, Phase.Reset)]
    [InlineData(Phase.Reset, Phase.Attract)]
    public void Every_phase_leaves_by_itself_within_its_limit(Phase from, Phase to)
    {
        var rig = new Rig();
        rig.DriveTo(from);
        double limit = rig.View.PhaseTimeLeft!.Value;
        double start = rig.Now;

        rig.RunUntil(() => rig.Phase != from, keepAlive: false, maxSeconds: limit + 1);

        Assert.Equal(to, rig.Log.OfType<PhaseChanged>().Last().To);
        if (from != Phase.Reset)                       // Reset restarts the clock
        {
            Assert.InRange(rig.Now - start, limit - Rig.Step, limit + (2 * Rig.Step));
        }
    }

    [Fact]
    public void The_last_round_goes_to_the_result()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Result);

        Assert.Equal(Phase.RoundResolve, rig.Log.OfType<PhaseChanged>().Last().From);
        Assert.Equal(rig.Cfg.RoundCount - 1, rig.View.RoundIndex);
    }
}

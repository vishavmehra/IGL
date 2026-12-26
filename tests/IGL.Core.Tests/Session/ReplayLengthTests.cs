using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

/// <summary>The replay ends about 1 s after its clip, between the title's reading time and the cap.</summary>
public sealed class ReplayLengthTests
{
    private static readonly Balance Cfg = new();

    [Fact]
    public void Replay_WithNoReport_LastsTheMaximum() => AssertLength(Cfg.ReplayMaxSeconds, ReplayFor());

    [Fact]
    public void Replay_EndsOneSecondAfterTheClip() => AssertLength(6.0, ReplayFor(5.0));

    [Fact]
    public void Replay_ShortClip_StillGivesTimeToReadTheTitle() => AssertLength(3.0, ReplayFor(0.5));

    [Fact]
    public void Replay_LateReport_NeverPassesTheMaximum() => AssertLength(Cfg.ReplayMaxSeconds, ReplayFor(8.6));

    [Fact]
    public void Replay_SecondReport_DoesNotMoveTheEnd() => AssertLength(6.0, ReplayFor(5.0, 5.5));

    [Fact]
    public void Replay_ReportBeforeTheReplay_IsIgnored()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Result);

        rig.Send(new ReplayFinished(rig.Now));

        rig.RunUntil(Phase.Replay);
        AssertLength(Cfg.ReplayMaxSeconds, ReplayFor(rig));
    }

    private static void AssertLength(double expected, double actual) =>
        Assert.InRange(actual, expected - 1e-6, expected + (2 * Rig.Step) + 1e-6);

    /// <summary>Seconds spent in Replay, with the clip's end reported at each given time into the phase.</summary>
    private static double ReplayFor(params double[] reports)
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Replay);
        return ReplayFor(rig, reports);
    }

    private static double ReplayFor(Rig rig, params double[] reports)
    {
        double start = rig.Log.OfType<PhaseChanged>().Single(e => e.To == Phase.Replay).At;
        foreach (double report in reports)
        {
            rig.RunUntil(() => rig.Now - start >= report - (Rig.Step / 2));
            rig.Send(new ReplayFinished(rig.Now));
        }

        rig.RunUntil(Phase.Initials);
        return rig.Log.OfType<PhaseChanged>().Single(e => e.From == Phase.Replay).At - start;
    }
}

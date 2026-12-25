using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Tests.Helpers;

namespace IGL.Core.Tests.Rules;

public class FightModelTests
{
    private static readonly Balance Cfg = new();
    private const double HitAt = 20;
    private const double OnTime = 10;
    private const double Late = 15.001;

    private static FightInput Input(double[] arrivals, int attackers = 3, double? orderAt = null, int calls = 0,
                                    int round = 1, double skill = 0.5, int mercy = 1) =>
        new(ZoneId.B_SITE, HitAt, attackers, arrivals, orderAt, calls, round, skill, mercy);

    private static double[] At(int count, double time = 17.9) => Enumerable.Repeat(time, count).ToArray();

    // balance.md 2.4 worked examples.
    [Fact]
    public void PWin_WorkedExample_EarlyRotate_Is084() =>
        Assert.Equal(0.84, FightModel.PWin(Input(At(4), orderAt: OnTime, calls: 2), Cfg), 9);

    [Fact]
    public void PWin_WorkedExample_Silence_Is009() =>
        Assert.Equal(0.09, FightModel.PWin(Input(At(1, 0)), Cfg), 9);

    [Fact]
    public void PWin_WorkedExample_LateRotate_Is010() =>
        Assert.Equal(0.10, FightModel.PWin(Input(new[] { 0, 19.5, 20.1, 20.1 }, orderAt: Late, calls: 1), Cfg), 9);

    [Theory]
    [InlineData(18.5, 0.60)]     // exactly SetupLeadSeconds early
    [InlineData(18.501, 0.45)]
    public void PWin_SetupBonus_NeedsEveryPresentArrivalEarly(double last, double expected) =>
        Assert.Equal(expected, FightModel.PWin(Input(new[] { 0, 0, last }, orderAt: OnTime), Cfg), 9);

    [Fact]
    public void PWin_SetupBonus_IgnoresDefendersStillRunning() =>
        Assert.Equal(0.42, FightModel.PWin(Input(new[] { 0, 0, 25.0 }, orderAt: OnTime), Cfg), 9);

    [Fact]
    public void PWin_NoCorrectOrder_GetsNoSetupBonus() =>
        Assert.Equal(0.45, FightModel.PWin(Input(At(3, 0)), Cfg), 9);

    [Theory]
    [InlineData(15.0, 0.60)]     // exactly RotationSeconds before the hit
    [InlineData(15.001, 0.40)]
    public void PWin_LatePenalty_StartsInsideRotationTime(double orderAt, double expected) =>
        Assert.Equal(expected, FightModel.PWin(Input(At(3, 0), orderAt: orderAt), Cfg), 9);

    [Theory]
    [InlineData(1, 0.48)]
    [InlineData(3, 0.54)]
    [InlineData(10, 0.54)]
    public void PWin_InfoBonus_IsCapped(int calls, double expected) =>
        Assert.Equal(expected, FightModel.PWin(Input(At(3, 0), calls: calls), Cfg), 9);

    [Fact]
    public void PWin_Extremes_AreClamped()
    {
        Assert.Equal(0.05, FightModel.PWin(Input(Array.Empty<double>(), attackers: 9), Cfg), 9);
        Assert.Equal(0.95, FightModel.PWin(Input(At(4), attackers: 0, orderAt: OnTime), Cfg), 9);
    }

    [Fact]
    public void RoundOne_Guarantee()
    {
        for (int defenders = 0; defenders <= 4; defenders++)
        for (int attackers = 2; attackers <= 9; attackers++)
        {
            var input = Input(At(defenders), attackers, orderAt: HitAt - Cfg.RotationSeconds, round: 0);

            Assert.True(FightModel.PWin(input, Cfg) >= 0.85);
            Assert.True(FightModel.Resolve(input, new FixedRng(0.84), Cfg).DefendersWon);
        }
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(15.001, 0)]
    [InlineData(10.0, 1)]
    public void PWin_RoundOneFloor_OnlyForOnTimeOrderInFirstRound(double? orderAt, int round) =>
        Assert.True(FightModel.PWin(Input(At(1, 0), orderAt: orderAt, round: round), Cfg) < 0.85);

    [Theory]
    [InlineData(null, 0.0)]
    [InlineData(null, 19.5)]
    [InlineData(10.0, 0.0)]
    [InlineData(10.0, 19.5)]     // the extra body costs the setup bonus
    [InlineData(16.0, 19.5)]
    [InlineData(10.0, 25.0)]
    public void PWin_MoreDefenders_NeverLowersIt(double? orderAt, double extraArrival)
    {
        for (int round = 0; round < 3; round++)
        for (int attackers = 2; attackers <= 9; attackers++)
        for (int early = 0; early < 4; early++)
        {
            double[] arrivals = At(early, 0);
            double before = FightModel.PWin(Input(arrivals, attackers, orderAt, round: round), Cfg);
            double after = FightModel.PWin(
                Input(arrivals.Append(extraArrival).ToArray(), attackers, orderAt, round: round), Cfg);

            Assert.True(after >= before - 1e-12);
        }
    }

    [Theory]
    [InlineData(0.44, true)]
    [InlineData(0.45, false)]
    public void Resolve_WinsWhenRollIsBelowPWin(double roll, bool won)
    {
        FightOutcome outcome = FightModel.Resolve(Input(new[] { 0, 20.0, 20.001 }, attackers: 2), new FixedRng(roll), Cfg);

        Assert.Equal((won, 2, false), (outcome.DefendersWon, outcome.Present, outcome.MercyUsed));
        Assert.Equal(0.45, outcome.PWin, 9);
    }

    [Fact]
    public void Resolve_Mercy_RerollsOnlyOnce()
    {
        var input = Input(At(3), orderAt: OnTime, skill: 0.1, mercy: 5);

        FightOutcome outcome = FightModel.Resolve(input, new FixedRng(0.99, 0.99, 0.0), Cfg);

        Assert.True(outcome.MercyUsed);
        Assert.False(outcome.DefendersWon);
    }

    [Fact]
    public void Resolve_Mercy_CanTurnTheLoss()
    {
        FightOutcome outcome =
            FightModel.Resolve(Input(At(3), orderAt: OnTime, skill: 0.1), new FixedRng(0.99, 0.0), Cfg);

        Assert.Equal((true, true), (outcome.DefendersWon, outcome.MercyUsed));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(6)]
    public void PWin_Retake_BeatsSilenceButNeverAnOnTimeRotate(int attackers)
    {
        for (int calls = 0; calls <= 3; calls++)
        {
            double retake = FightModel.PWin(
                Input(Array.Empty<double>(), attackers, calls: calls) with { Retakers = 4 }, Cfg);
            // The worst on-time rotate: everyone arrives in time but too late for the setup bonus.
            double rotate = FightModel.PWin(Input(At(4, HitAt), attackers, orderAt: OnTime, calls: calls), Cfg);
            double silent = FightModel.PWin(Input(At(1), attackers, calls: calls), Cfg);

            Assert.True(retake <= rotate);
            Assert.True(retake >= silent);
            if (rotate < Cfg.PWinMax) Assert.True(retake < rotate || rotate == Cfg.PWinMin);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void PWin_LateRetake_StillBeatsSilence(int attackers)
    {
        // A retake ignores when it was called, so the latest possible call is worth this too.
        double retake = FightModel.PWin(Input(Array.Empty<double>(), attackers) with { Retakers = 4 }, Cfg);

        Assert.True(retake > FightModel.PWin(Input(At(1, 0), attackers), Cfg));
    }

    [Fact]
    public void Resolve_Retake_CountsTheWholeSquadAndTakesThePenalty()
    {
        FightInput input = Input(Array.Empty<double>(), attackers: 3) with { Retakers = 4 };

        FightOutcome outcome = FightModel.Resolve(input, new FixedRng(0.0), Cfg);

        Assert.Equal((true, 4, false), (outcome.DefendersWon, outcome.Present, outcome.MercyUsed));
        Assert.Equal(Cfg.FightBase + Cfg.FightPerBodyDiff - Cfg.FightRetakePenalty, outcome.PWin, 9);
    }

    [Theory]
    [InlineData(0.30, 1, 10.0)]   // not a novice
    [InlineData(0.1, 0, 10.0)]    // already spent
    [InlineData(0.1, 1, null)]    // no correct order
    public void Resolve_Mercy_NotGranted(double skill, int left, double? orderAt)
    {
        var input = Input(At(3), orderAt: orderAt, skill: skill, mercy: left);

        FightOutcome outcome = FightModel.Resolve(input, new FixedRng(0.99, 0.0), Cfg);

        Assert.Equal((false, false), (outcome.DefendersWon, outcome.MercyUsed));
    }
}

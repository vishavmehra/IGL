using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Core.Tests.Rules;

public class TimingTests
{
    private static readonly Balance Cfg = new();
    private const double Eps = 1e-6;

    [Theory]
    [InlineData(10.8, 10.0, 0.8)]
    [InlineData(10.0, 10.0, 0.05)]   // on the flash
    [InlineData(9.9, 10.0, 0.05)]    // early onset
    [InlineData(10.05, 10.0, 0.05)]
    public void Reaction_AnyOnset_IsClampedToMinimum(double onset, double shownAt, double expected) =>
        Assert.Equal(expected, Timing.Reaction(onset, shownAt, Cfg), 6);

    [Theory]
    [InlineData(10.0 - 0.15 + Eps, true)]     // just inside early tolerance
    [InlineData(10.0 - 0.15 - Eps, false)]
    [InlineData(10.0, true)]
    [InlineData(11.6 + 1.2 - Eps, true)]      // window end plus grace
    [InlineData(11.6 + 1.2 + Eps, false)]
    public void IsCallable_AtBoundaries_AppliesToleranceAndGrace(double onset, bool expected) =>
        Assert.Equal(expected, Timing.IsCallable(onset, 10.0, 1.6, Cfg));

    // balance.md 2.2 worked examples.
    [Theory]
    [InlineData(0.05, 150)]
    [InlineData(0.40, 150)]
    [InlineData(0.80, 127)]
    [InlineData(1.20, 104)]
    [InlineData(1.70, 75)]
    [InlineData(2.50, 29)]
    [InlineData(3.00, 0)]
    [InlineData(5.00, 0)]
    public void SpeedBonus_WorkedExamples_MatchBalanceDoc(double reaction, int expected) =>
        Assert.Equal(expected, Timing.SpeedBonus(reaction, Cfg));
}

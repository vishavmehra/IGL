using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Rules;

namespace IGL.Core.Tests.Rounds;

public class DirectorTests
{
    private static readonly Balance Cfg = new();

    private static CallRecord Call(CallVerdict verdict, double reaction) =>
        new(0, 0, reaction, ZoneId.MID, null, verdict, 0);

    private static DirectorState AtSkill(double skill) => DirectorState.Initial(Cfg) with { SkillEstimate = skill };

    [Fact]
    public void Update_WorkedExample_MatchesBalanceDoc()
    {
        var s = DirectorState.Initial(Cfg);

        s = Director.Update(s, Call(CallVerdict.Correct, 0.9), Cfg);
        Assert.Equal(1.39, s.EmaReaction, 9);
        Assert.Equal(0.65, s.EmaAccuracy, 9);

        s = Director.Update(s, Call(CallVerdict.Correct, 0.7), Cfg);
        Assert.Equal(1.183, s.EmaReaction, 9);
        Assert.Equal(0.755, s.EmaAccuracy, 9);

        s = Director.RecordOrder(s, true, Cfg);
        // 0.5 * (1.8 - 1.183) / 1.2 + 0.4 * 0.755 + 0.1 * 1; the doc prints it rounded as 0.66.
        Assert.Equal((0.5 * 0.617 / 1.2) + 0.302 + 0.1, s.SkillEstimate, 9);
        Assert.Equal(2, s.Samples);
        Assert.Equal((1, 1), (s.OrdersGiven, s.OrdersOnTime));

        var p = Director.Params(s, 1, Cfg);
        Assert.Equal(1.07, p.RevealWindow, 2);
        Assert.Equal(2.81, p.Gap, 2);
        Assert.Equal(2, p.MaxPerReveal);
        Assert.Equal(0, p.FakeProbability);
    }

    [Fact]
    public void Update_NoTarget_ChangesNothing()
    {
        var s = DirectorState.Initial(Cfg);
        Assert.Equal(s, Director.Update(s, Call(CallVerdict.NoTarget, 0), Cfg));
    }

    [Theory]
    [InlineData(CallVerdict.Wrong)]
    [InlineData(CallVerdict.FriendlyFire)]
    public void Update_MissedCall_LowersAccuracyAndKeepsReaction(CallVerdict verdict)
    {
        var s = Director.Update(DirectorState.Initial(Cfg), Call(verdict, 0.1), Cfg);
        Assert.Equal(1.6, s.EmaReaction, 9);
        Assert.Equal(0.35, s.EmaAccuracy, 9);
        Assert.Equal(1, s.Samples);
    }

    [Fact]
    public void Update_Adjacent_MovesReactionButCountsAsNotCorrect()
    {
        var s = Director.Update(DirectorState.Initial(Cfg), Call(CallVerdict.Adjacent, 0.9), Cfg);
        Assert.Equal(1.39, s.EmaReaction, 9);
        Assert.Equal(0.35, s.EmaAccuracy, 9);
    }

    [Fact]
    public void Skill_ExtremePlay_StaysWithinZeroAndOne()
    {
        var best = DirectorState.Initial(Cfg);
        var worst = DirectorState.Initial(Cfg);
        for (int i = 0; i < 200; i++)
        {
            best = Director.RecordOrder(Director.Update(best, Call(CallVerdict.Correct, 0.05), Cfg), true, Cfg);
            worst = Director.RecordOrder(Director.Update(worst, Call(CallVerdict.Adjacent, 30), Cfg), false, Cfg);
        }

        Assert.InRange(best.SkillEstimate, 0.999, 1.0);
        Assert.InRange(worst.SkillEstimate, 0.0, 0.001);
    }

    [Fact]
    public void Params_RisingSkill_OnlyGetsHarderWithinBounds()
    {
        var previous = Director.Params(AtSkill(0), 2, Cfg);
        for (int i = 0; i <= 1000; i++)
        {
            var p = Director.Params(AtSkill(i / 1000.0), 2, Cfg);
            Assert.InRange(p.RevealWindow, Cfg.RevealWindowMin - 1e-9, Cfg.RevealWindowMax);
            Assert.InRange(p.Gap, Cfg.GapMin - 1e-9, Cfg.GapMax);
            Assert.InRange(p.MaxPerReveal, 1, Cfg.MaxSilhouettesPerReveal);
            Assert.InRange(p.FakeProbability, Cfg.FakePMin, Cfg.FakePMax + 1e-9);
            Assert.True(p.RevealWindow <= previous.RevealWindow);
            Assert.True(p.Gap <= previous.Gap);
            Assert.True(p.MaxPerReveal >= previous.MaxPerReveal);
            Assert.True(p.FakeProbability >= previous.FakeProbability);
            previous = p;
        }

        Assert.Equal(Cfg.MaxSilhouettesPerReveal, previous.MaxPerReveal);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.283)]         // where every player starts
    [InlineData(0.5)]
    [InlineData(0.66)]
    [InlineData(0.99)]
    public void Params_RoundThree_FlashesShorterThanRoundTwoAtEqualSkill(double skill)
    {
        double second = Director.Params(AtSkill(skill), 1, Cfg).RevealWindow;
        double third = Director.Params(AtSkill(skill), 2, Cfg).RevealWindow;

        Assert.True(third < second, $"round 3 {third} is not under round 2 {second}");
        Assert.True(third >= Cfg.RevealWindowMin, $"round 3 {third} is under the minimum");
    }

    [Fact]
    public void Params_RoundThree_AtTopSkill_StopsAtTheMinimumWindow() =>
        Assert.Equal(Cfg.RevealWindowMin, Director.Params(AtSkill(1), 2, Cfg).RevealWindow, 9);

    [Theory]
    [InlineData(0.0, 1.6)]
    [InlineData(0.5, 1.2)]
    [InlineData(1.0, 0.8)]
    public void Params_RoundTwo_WindowFollowsSkillOnly(double skill, double expected) =>
        Assert.Equal(expected, Director.Params(AtSkill(skill), 1, Cfg).RevealWindow, 9);

    [Theory]
    [InlineData(0.0, 1, 2)]     // round 2 always allows a pair
    [InlineData(0.0, 2, 1)]
    [InlineData(0.34, 2, 2)]
    [InlineData(0.66, 2, 2)]
    [InlineData(0.67, 1, 3)]    // three is reachable without a perfect score
    [InlineData(1.0, 2, 3)]
    public void Params_GroupSize_FollowsSkill(double skill, int round, int expected) =>
        Assert.Equal(expected, Director.Params(AtSkill(skill), round, Cfg).MaxPerReveal);

    [Fact]
    public void Params_FirstRound_IsEasiestAtAnySkill()
    {
        var expected = new DirectorParams(Cfg.RevealWindowMax, Cfg.GapMax, 1, 0);
        Assert.Equal(expected, Director.Params(AtSkill(0), 0, Cfg));
        Assert.Equal(expected, Director.Params(AtSkill(1), 0, Cfg));
    }
}

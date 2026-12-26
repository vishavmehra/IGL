using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Tests.Helpers;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Rules;

public class ScoreModelTests
{
    private static readonly Balance Cfg = new();
    private static readonly ArenaGraph Arena = new();

    private static RevealInstance Shown(int id, ZoneId zone, double shownAt = 10, int count = 2,
                                        bool friendly = false, bool called = false, double window = 1.6) =>
        new(new RevealEvent(shownAt, zone, count, friendly, window), id, shownAt, called);

    private static CallRecord Call(ZoneId zone, double onset, int? count, params RevealInstance[] reveals) =>
        ScoreModel.ScoreCall(new ParsedUtterance(count, zone, null, "", 1f, false), onset, reveals, Arena, Cfg);

    private static CallRecord Record(CallVerdict verdict, int points = 100, double reaction = 1.0) =>
        new(0, 0, reaction, ZoneId.MID, null, verdict, points);

    // Speed bonus at 0.40 / 1.20 / 3.00 s, and count right / wrong / missing.
    [Theory]
    [InlineData(10.4, null, 250)]
    [InlineData(10.4, 2, 300)]
    [InlineData(10.4, 3, 240)]
    [InlineData(11.2, null, 204)]
    [InlineData(13.0, null, 100)]   // still inside window plus grace (hides at 12.8 with 1.6)
    public void ScoreCall_CorrectZone_AddsZoneCountAndSpeed(double onset, int? count, int points)
    {
        CallRecord r = Call(ZoneId.B_MAIN, onset, count, Shown(3, ZoneId.B_MAIN, window: 2.0));

        Assert.Equal(CallVerdict.Correct, r.Verdict);
        Assert.Equal(points, r.Points);
        Assert.Equal(3, r.RevealId);
        Assert.Equal(ZoneId.B_MAIN, r.Said);
        Assert.Equal(count, r.CountSaid);
        Assert.Equal(onset - 10, r.ReactionSec, 6);
        Assert.Equal(onset, r.OnsetAt);
    }

    [Fact]
    public void ScoreCall_LateWithinGrace_MatchesHiddenReveal() =>
        Assert.Equal(CallVerdict.Correct, Call(ZoneId.VENT, 12.79, null, Shown(1, ZoneId.VENT)).Verdict);

    [Fact]
    public void ScoreCall_EarlyWithinTolerance_UsesMinimumReaction()
    {
        CallRecord r = Call(ZoneId.VENT, 9.9, null, Shown(1, ZoneId.VENT));

        Assert.Equal(0.05, r.ReactionSec, 6);
        Assert.Equal(250, r.Points);
    }

    [Theory]
    [InlineData(9.8, false)]     // before the flash
    [InlineData(12.81, false)]   // grace expired
    [InlineData(10.5, true)]     // already called
    public void ScoreCall_NoCandidate_IsNoTarget(double onset, bool called)
    {
        CallRecord r = Call(ZoneId.VENT, onset, 2, Shown(1, ZoneId.VENT, called: called));

        Assert.Equal(new CallRecord(CallRecord.NoReveal, onset, 0, ZoneId.VENT, 2, CallVerdict.NoTarget, 0), r);
    }

    [Fact]
    public void ScoreCall_DoesNotModifyReveals()
    {
        var reveals = new[] { Shown(1, ZoneId.VENT) };

        Call(ZoneId.VENT, 10.5, null, reveals);

        Assert.False(reveals[0].Called);
    }

    [Fact]
    public void Matching_SameZoneTwice_PrefersMostRecent() =>
        Assert.Equal(2, Call(ZoneId.MID, 11, null, Shown(2, ZoneId.MID, 10.5), Shown(1, ZoneId.MID)).RevealId);

    [Fact]
    public void Matching_SimultaneousReveals_PrefersSameZoneOverNewer() =>
        Assert.Equal(1, Call(ZoneId.VENT, 11, null, Shown(1, ZoneId.VENT), Shown(2, ZoneId.A_LONG, 10.5)).RevealId);

    [Fact]
    public void Matching_Friendly_SameZone_IsFriendlyFire()
    {
        CallRecord r = Call(ZoneId.B_MAIN, 10.4, 2, Shown(1, ZoneId.B_MAIN, friendly: true));

        Assert.Equal(CallVerdict.FriendlyFire, r.Verdict);
        Assert.Equal(-75, r.Points);
    }

    [Fact]
    public void ApplyCall_NoTarget_ChangesNothing()
    {
        var sheet = new ScoreSheet { Streak = 2, Total = 50 };

        Assert.Equal(0, ScoreModel.ApplyCall(sheet, Record(CallVerdict.NoTarget, 0, 0), Cfg));
        Assert.Equal((50, 2, 0, double.MaxValue), (sheet.Total, sheet.Streak, sheet.CallsTotal, sheet.FastestReaction));
    }

    [Fact]
    public void ApplyCall_ConsecutiveCorrect_AddsStreakUpToCap()
    {
        var sheet = new ScoreSheet();
        var added = Enumerable.Range(0, 7)
            .Select(_ => ScoreModel.ApplyCall(sheet, Record(CallVerdict.Correct), Cfg)).ToArray();

        Assert.Equal(new[] { 100, 125, 150, 175, 200, 200, 200 }, added);
        Assert.Equal((1150, 1150, 7, 7, 7),
                     (sheet.Total, sheet.CallPoints, sheet.Streak, sheet.CallsCorrect, sheet.CallsTotal));
    }

    [Theory]
    [InlineData(CallVerdict.Adjacent)]
    [InlineData(CallVerdict.Wrong)]
    [InlineData(CallVerdict.FriendlyFire)]
    public void ApplyCall_NotCorrect_ResetsStreak(CallVerdict verdict)
    {
        var sheet = new ScoreSheet { Streak = 3 };

        ScoreModel.ApplyCall(sheet, Record(verdict, -50), Cfg);

        Assert.Equal((0, -50, 1, 0), (sheet.Streak, sheet.Total, sheet.CallsTotal, sheet.CallsCorrect));
    }

    [Fact]
    public void ApplyCall_FastestReaction_IgnoresWrongCalls()
    {
        var sheet = new ScoreSheet();

        ScoreModel.ApplyCall(sheet, Record(CallVerdict.Correct, reaction: 1.0), Cfg);
        ScoreModel.ApplyCall(sheet, Record(CallVerdict.Adjacent, reaction: 0.7), Cfg);
        ScoreModel.ApplyCall(sheet, Record(CallVerdict.Wrong, reaction: 0.1), Cfg);

        Assert.Equal(0.7, sheet.FastestReaction);
    }

    [Theory]
    [InlineData(OrderId.ROTATE_A, 15.0, ZoneId.A_SITE, true, true, 200)]
    [InlineData(OrderId.ROTATE_B, 3.0, ZoneId.B_SITE, true, true, 200)]
    [InlineData(OrderId.ROTATE_A, 15.001, ZoneId.A_SITE, true, false, 80)]
    [InlineData(OrderId.ROTATE_B, 3.0, ZoneId.A_SITE, false, false, -100)]
    [InlineData(OrderId.HOLD, 3.0, ZoneId.A_SITE, false, false, 0)]
    [InlineData(OrderId.PUSH_MID, 3.0, ZoneId.A_SITE, false, false, 0)]
    [InlineData(OrderId.FALL_BACK, 3.0, ZoneId.A_SITE, false, false, 0)]
    [InlineData(null, 3.0, ZoneId.A_SITE, false, false, 0)]
    public void ScoreOrder_AgainstHitAt20(OrderId? order, double at, ZoneId site, bool right, bool onTime, int pts) =>
        Assert.Equal(new OrderScore(right, onTime, pts), ScoreModel.ScoreOrder(order, at, site, 20, Cfg));

    [Fact]
    public void Apply_OrderReadFakeAndWin_UpdateTheirBuckets()
    {
        var sheet = new ScoreSheet();

        ScoreModel.ApplyOrder(sheet, new OrderScore(false, false, -100));
        Assert.Equal(-100, sheet.Total);
        Assert.Equal(120, ScoreModel.ApplyReadFake(sheet, Cfg));
        Assert.Equal(200, ScoreModel.ApplyRoundWin(sheet, Cfg));

        Assert.Equal((220, 20, 200, 1), (sheet.Total, sheet.OrderPoints, sheet.RoundPoints, sheet.RoundsWon));
    }

    // Friendly shown at 10, hidden at 11.6, grace 1.0.
    [Theory]
    [InlineData(OrderId.HOLD, 10.0, true)]
    [InlineData(OrderId.HOLD, 12.599, true)]
    [InlineData(OrderId.HOLD, 12.601, false)]
    [InlineData(OrderId.HOLD, 9.999, false)]
    [InlineData(OrderId.ROTATE_A, 10.5, false)]
    public void IsReadFake_HoldDuringFriendly(OrderId order, double at, bool expected) =>
        Assert.Equal(expected, ScoreModel.IsReadFake(order, at, new[] { Shown(1, ZoneId.VENT, friendly: true) }, Cfg));

    [Fact]
    public void IsReadFake_EnemyRevealOnly_IsFalse() =>
        Assert.False(ScoreModel.IsReadFake(OrderId.HOLD, 10.5, new[] { Shown(1, ZoneId.VENT) }, Cfg));

    [Fact]
    public void BestCall_PicksMostPointsThenFastest()
    {
        CallRecord slow = Record(CallVerdict.Correct, 200, 1.2);
        CallRecord fast = Record(CallVerdict.Adjacent, 200, 0.9);
        CallRecord[] calls = { Record(CallVerdict.Correct, 150), slow, fast, Record(CallVerdict.Wrong, 900) };

        Assert.Same(fast, ScoreModel.BestCall(calls));
        Assert.Null(ScoreModel.BestCall(new[] { Record(CallVerdict.Wrong), Record(CallVerdict.NoTarget) }));
    }

    // balance.md 3.1: rounds of 1,025 / 1,585 / 1,320. The mid enemy in round 2 adds the push-mid 60.
    [Fact]
    public void TheoreticalMax_BalanceDocScenario_Is3930()
    {
        RoundScript r1 = new ScriptBuilder().Reveal(2.5, ZoneId.A_LONG).Reveal(6, ZoneId.A_SHORT).Build();
        RoundScript r2 = new ScriptBuilder().Reveal(2.5, ZoneId.B_MAIN).Reveal(6, ZoneId.VENT)
            .Reveal(9, ZoneId.MID).Build();
        RoundScript r3 = new ScriptBuilder().Reveal(2.5, ZoneId.A_LONG).Reveal(4, ZoneId.VENT, friendly: true)
            .Reveal(6, ZoneId.A_SHORT).Build();

        Assert.Equal(1025, ScoreModel.TheoreticalMax(new[] { r1 }, Cfg));
        Assert.Equal(2610, ScoreModel.TheoreticalMax(new[] { r1, r2 }, Cfg));
        Assert.Equal(3930, ScoreModel.TheoreticalMax(new[] { r1, r2, r3 }, Cfg));
    }
}

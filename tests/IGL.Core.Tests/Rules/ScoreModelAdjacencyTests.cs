using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Rules;

/// <summary>Matching cases that depend on the zone graph.</summary>
public class ScoreModelAdjacencyTests
{
    private static readonly Balance Cfg = new();
    private static readonly ArenaGraph Arena = new();

    private static RevealInstance Shown(int id, ZoneId zone, double shownAt = 10, bool friendly = false) =>
        new(new RevealEvent(shownAt, zone, 2, friendly, 1.6), id, shownAt, false);

    private static CallRecord Call(ZoneId zone, int? count, params RevealInstance[] reveals) =>
        ScoreModel.ScoreCall(new ParsedUtterance(count, zone, null, "", 1f, false), 11.2, reveals, Arena, Cfg);

    [Theory]
    [InlineData(null, 144)]   // 40 + 104 speed
    [InlineData(2, 194)]
    [InlineData(3, 134)]
    public void ScoreCall_AdjacentZone_ScoresPartCredit(int? count, int points)
    {
        CallRecord r = Call(ZoneId.B_SITE, count, Shown(1, ZoneId.B_MAIN));

        Assert.Equal((CallVerdict.Adjacent, points), (r.Verdict, r.Points));
    }

    [Theory]
    [InlineData(null, -50)]
    [InlineData(2, 0)]
    [InlineData(3, -60)]
    public void ScoreCall_FarZone_IsWrongWithoutSpeedBonus(int? count, int points)
    {
        CallRecord r = Call(ZoneId.A_LONG, count, Shown(1, ZoneId.VENT));

        Assert.Equal((CallVerdict.Wrong, points, 1), (r.Verdict, r.Points, r.RevealId));
    }

    [Fact]
    public void Matching_SimultaneousReveals_PrefersAdjacentOverNewer() =>
        Assert.Equal(1, Call(ZoneId.B_SITE, null, Shown(1, ZoneId.VENT), Shown(2, ZoneId.A_LONG, 10.5)).RevealId);

    [Fact]
    public void Matching_NoNearbyReveal_TakesMostRecent() =>
        Assert.Equal(2, Call(ZoneId.TOWER, null, Shown(2, ZoneId.A_LONG, 10.5), Shown(1, ZoneId.VENT)).RevealId);

    [Fact]
    public void Matching_Friendly_Adjacent_IsFriendlyFire() =>
        Assert.Equal(CallVerdict.FriendlyFire,
                     Call(ZoneId.B_SITE, null, Shown(1, ZoneId.VENT, friendly: true)).Verdict);

    [Fact]
    public void Matching_Friendly_FarZone_IsNeverTheFallback()
    {
        Assert.Equal(CallVerdict.NoTarget,
                     Call(ZoneId.A_LONG, null, Shown(1, ZoneId.VENT, friendly: true)).Verdict);
        Assert.Equal(2, Call(ZoneId.TOWER, null, Shown(1, ZoneId.VENT, 10.5, friendly: true),
                             Shown(2, ZoneId.A_LONG)).RevealId);
    }
}

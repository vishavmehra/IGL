using IGL.Core.Arena;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Squad;

public class SquadMovementTests
{
    private static readonly ArenaGraph Arena = new();

    private static BotPlan Straight(double departAt, double arriveAt) => new(BotId.Nova, ZoneId.B_SITE,
        OrderId.ROTATE_B, new ArenaPoint[] { new(0, 0), new(100, 0), new(100, 300) }, departAt, arriveAt);

    [Fact]
    public void Default_Squad_StandsOnDefaultZones()
    {
        var squad = SquadMovement.Default(Arena);

        Assert.Equal(0, squad.Time);
        Assert.Equal(new[] { BotId.Nova, BotId.Rook, BotId.Echo, BotId.Vale }, squad.Bots.Select(b => b.Id));
        var zones = new[] { ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE };
        Assert.Equal(zones.Select(z => (ZoneId?)z), squad.Bots.Select(b => b.Destination));
        Assert.Equal(zones.Select(Arena.Center), squad.Bots.Select(b => b.Position));
        Assert.All(squad.Bots, b => Assert.Equal(0, b.ArriveAt));
    }

    [Fact]
    public void Apply_Plan_CopiesFieldsWithoutMovingOrAdvancingTime()
    {
        var squad = SquadMovement.Default(Arena);
        var plan = Straight(1, 5);

        SquadMovement.Apply(squad, new[] { plan });

        var nova = squad.Bots[0];
        Assert.Equal((plan.Destination, plan.Order, plan.DepartAt, plan.ArriveAt),
            (nova.Destination, nova.Order, nova.DepartAt, nova.ArriveAt));
        Assert.Same(plan.Path, nova.Path);
        Assert.Equal(Arena.Center(ZoneId.A_SITE), nova.Position);
        Assert.Equal(0, squad.Time);
    }

    [Fact]
    public void Advance_AlongPath_InterpolatesByDistanceAndClamps()
    {
        var squad = SquadMovement.Default(Arena);
        SquadMovement.Apply(squad, new[] { Straight(1, 5) });

        SquadMovement.Advance(squad, 0.5);
        Assert.Equal(Arena.Center(ZoneId.A_SITE), squad.Bots[0].Position);
        SquadMovement.Advance(squad, 2.5);      // t = 3, halfway: 200 of 400 px
        Assert.Equal(new ArenaPoint(100, 100), squad.Bots[0].Position);
        SquadMovement.Advance(squad, 10);
        Assert.Equal(new ArenaPoint(100, 300), squad.Bots[0].Position);
        Assert.Equal(13, squad.Time, 9);
    }

    [Fact]
    public void Advance_NonZeroStartTime_KeepsTimeInStepWithPlans()
    {
        var squad = SquadMovement.Default(Arena);
        squad.Time = 40;    // the engine sets this to SessionState.Now at round start
        SquadMovement.Apply(squad, Orders.Plan(OrderId.ROTATE_B, squad, 40, Arena, new()));

        for (var i = 0; i < 300; i++) SquadMovement.Advance(squad, 1.0 / 60);

        Assert.Equal(45, squad.Time, 6);
        var site = Arena.Center(ZoneId.B_SITE);
        Assert.All(squad.Bots, b =>
        {
            Assert.Equal(site.X, b.Position.X, 6);
            Assert.Equal(site.Y, b.Position.Y, 6);
        });
    }

    [Fact]
    public void ArrivalTimes_Site_ListsOnlyBotsHeadingThere()
    {
        var squad = SquadMovement.Default(Arena);
        squad.Bots[0].ArriveAt = 3;

        Assert.Equal(new double[] { 3 }, SquadMovement.ArrivalTimes(squad, ZoneId.A_SITE));
        Assert.Equal(new double[] { 0 }, SquadMovement.ArrivalTimes(squad, ZoneId.B_SITE));
        Assert.Empty(SquadMovement.ArrivalTimes(squad, ZoneId.VENT));
    }
}

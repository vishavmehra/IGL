using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Squad;

public class OrdersTests
{
    private static readonly ArenaGraph Arena = new();
    private static readonly Balance Cfg = new();
    private const double Frame = 1.0 / 60;

    private static double Distance(ArenaPoint a, ArenaPoint b) => Math.Sqrt(
        Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static void Give(SquadState squad, OrderId order) =>
        SquadMovement.Apply(squad, Orders.Plan(order, squad, squad.Time, Arena, Cfg));

    private static void Run(SquadState squad, double seconds)
    {
        var end = squad.Time + seconds;
        while (squad.Time < end) SquadMovement.Advance(squad, Math.Min(Frame, end - squad.Time));
    }

    private static BotState Bot(SquadState squad, BotId id) => squad.Bots.Single(b => b.Id == id);

    private static ArenaPoint Target(ZoneId? zone) => zone is { } z ? Arena.Center(z) : Arena.DefenderSpawn;

    [Theory]
    [InlineData(OrderId.ROTATE_A, ZoneId.A_SITE, ZoneId.A_SITE, ZoneId.A_SITE, ZoneId.A_SITE)]
    [InlineData(OrderId.ROTATE_B, ZoneId.B_SITE, ZoneId.B_SITE, ZoneId.B_SITE, ZoneId.B_SITE)]
    [InlineData(OrderId.HOLD, ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE)]
    [InlineData(OrderId.PUSH_MID, ZoneId.A_SITE, ZoneId.MID, ZoneId.MID, ZoneId.B_SITE)]
    [InlineData(OrderId.FALL_BACK, null, null, null, null)]
    public void Plan_EveryOrder_SendsEachBotToItsTarget(OrderId order, ZoneId? nova, ZoneId? rook, ZoneId? echo,
        ZoneId? vale)
    {
        var squad = SquadMovement.Default(Arena);

        var plans = Orders.Plan(order, squad, 0, Arena, Cfg);

        Assert.Equal(new[] { BotId.Nova, BotId.Rook, BotId.Echo, BotId.Vale }, plans.Select(p => p.Bot));
        Assert.Equal(new[] { nova, rook, echo, vale }, plans.Select(p => p.Destination));
        foreach (var plan in plans)
        {
            Assert.Equal(order, plan.Order);
            Assert.Equal(Bot(squad, plan.Bot).Position, plan.Path[0]);
            Assert.Equal(Target(plan.Destination), plan.Path[^1]);
            Assert.Equal(Cfg.OrderReactSeconds, plan.DepartAt, 9);
        }
    }

    [Fact]
    public void Plan_DoesNotModifyTheSquad()
    {
        var squad = SquadMovement.Default(Arena);

        Orders.Plan(OrderId.FALL_BACK, squad, 1, Arena, Cfg);

        Assert.All(squad.Bots, b => Assert.Null(b.Order));
        Assert.Equal(ZoneId.A_SITE, Bot(squad, BotId.Nova).Destination);
        Assert.Equal(Arena.Center(ZoneId.A_SITE), Bot(squad, BotId.Nova).Position);
    }

    [Fact]
    public void Plan_SiteToSite_TakesExactlyRotationSeconds()
    {
        var plans = Orders.Plan(OrderId.ROTATE_B, SquadMovement.Default(Arena), 10, Arena, Cfg);

        Assert.Equal(10 + Cfg.RotationSeconds, plans.Single(p => p.Bot == BotId.Nova).ArriveAt, 9);
    }

    [Fact]
    public void Plan_BotAlreadyThere_KeepsItsArrivalTime()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.ROTATE_A);
        Run(squad, 8);
        var arrived = Bot(squad, BotId.Echo).ArriveAt;

        Give(squad, OrderId.ROTATE_A);

        Assert.Equal(arrived, Bot(squad, BotId.Echo).ArriveAt);
        Assert.Equal(0, Bot(squad, BotId.Nova).ArriveAt);
        Assert.Equal(BotActivity.Holding, BehaviourTree.Evaluate(Bot(squad, BotId.Echo), squad.Time, false));
    }

    [Fact]
    public void Plan_ReversedBeforeDeparting_DoesNotKeepTheCancelledArrival()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.ROTATE_B);
        Run(squad, Cfg.OrderReactSeconds / 2);

        Give(squad, OrderId.ROTATE_A);

        Assert.Equal(squad.Time, Bot(squad, BotId.Nova).ArriveAt, 9);
    }

    [Fact]
    public void Plan_ReOrderedMidMove_StartsFromCurrentPosition()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.ROTATE_B);
        Run(squad, 2);
        var before = squad.Bots.ToDictionary(b => b.Id, b => b.Position);
        Assert.NotEqual(Arena.Center(ZoneId.A_SITE), before[BotId.Nova]);

        var plans = Orders.Plan(OrderId.ROTATE_A, squad, squad.Time, Arena, Cfg);

        foreach (var plan in plans) Assert.Equal(before[plan.Bot], plan.Path[0]);
        var nova = plans.Single(p => p.Bot == BotId.Nova);
        Assert.True(nova.ArriveAt - squad.Time < Cfg.RotationSeconds / 2, "short way back");
    }

    [Fact]
    public void Plan_RepeatedWhileRunning_DoesNotDelayArrival()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.ROTATE_B);
        var expected = squad.Bots.Select(b => b.ArriveAt).ToArray();

        for (var i = 0; i < 8; i++)
        {
            Run(squad, 0.5);
            Give(squad, OrderId.ROTATE_B);
        }

        // Vale was already home; everyone else must keep the original schedule.
        Assert.Equal(expected.Take(3), squad.Bots.Take(3).Select(b => b.ArriveAt));
    }

    [Theory]
    [InlineData(OrderId.ROTATE_A, ZoneId.A_SITE)]
    [InlineData(OrderId.ROTATE_B, ZoneId.B_SITE)]
    public void Plan_GivenRotationSecondsBeforeHit_AlwaysArrivesInTime(OrderId order, ZoneId site)
    {
        // Every earlier order, interrupted every 0.35 s, plus places no order leads to.
        var starts = new List<SquadState>();
        foreach (var earlier in Enum.GetValues<OrderId>())
            for (var wait = 0.0; wait <= 6; wait += 0.35)
            {
                var squad = SquadMovement.Default(Arena);
                Give(squad, earlier);
                Run(squad, wait);
                starts.Add(squad);
            }
        foreach (var point in new[] { new ArenaPoint(0, 0), new(1920, 1080), new(1760, 500), new(330, 250) })
        {
            var squad = SquadMovement.Default(Arena);
            foreach (var bot in squad.Bots) (bot.Position, bot.Path) = (point, new[] { point });
            starts.Add(squad);
        }

        foreach (var squad in starts)
        {
            var hitAt = squad.Time + Cfg.RotationSeconds + 0.137;
            SquadMovement.Apply(squad, Orders.Plan(order, squad, hitAt - Cfg.RotationSeconds, Arena, Cfg));

            var arrivals = SquadMovement.ArrivalTimes(squad, site);
            Assert.Equal(4, arrivals.Count);
            Assert.All(arrivals, a => Assert.True(a <= hitAt, $"{a} > {hitAt}"));

            SquadMovement.Advance(squad, hitAt - squad.Time);
            Assert.All(squad.Bots, b => Assert.True(Distance(b.Position, Arena.Center(site)) < 1e-6));
        }
    }

    [Fact]
    public void Plan_PushMid_ReachesMidWithinPushMidSeconds()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.PUSH_MID);

        Assert.Equal(2, SquadMovement.ArrivalTimes(squad, ZoneId.MID).Count);
        Assert.All(SquadMovement.ArrivalTimes(squad, ZoneId.MID),
            a => Assert.True(a <= Cfg.PushMidSeconds));
        Run(squad, Cfg.PushMidSeconds);
        Assert.Equal(Arena.Center(ZoneId.MID), Bot(squad, BotId.Rook).Position);
        Assert.Equal(Arena.Center(ZoneId.MID), Bot(squad, BotId.Echo).Position);
    }

    [Fact]
    public void Plan_PushMidFromSpawn_TakesPushMidSeconds()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.FALL_BACK);
        Run(squad, 10);
        var at = squad.Time;

        Give(squad, OrderId.PUSH_MID);

        Assert.Equal(at + Cfg.PushMidSeconds, Bot(squad, BotId.Echo).ArriveAt, 9);
    }

    [Fact]
    public void Plan_FallBack_EveryoneEndsAtSpawn()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.FALL_BACK);
        Run(squad, Cfg.RotationSeconds);

        Assert.All(squad.Bots, b => Assert.Equal(Arena.DefenderSpawn, b.Position));
        Assert.Empty(SquadMovement.ArrivalTimes(squad, ZoneId.A_SITE));
    }

    [Fact]
    public void Plan_HoldAfterRotate_ReturnsToDefaults()
    {
        var squad = SquadMovement.Default(Arena);
        Give(squad, OrderId.ROTATE_B);
        Run(squad, 3);
        Give(squad, OrderId.HOLD);
        Run(squad, Cfg.RotationSeconds);

        var expected = SquadMovement.Default(Arena).Bots.Select(b => b.Position);
        Assert.Equal(expected, squad.Bots.Select(b => b.Position));
    }

    [Fact]
    public void Advance_ThroughManyOrders_NeverJumps()
    {
        var speed = Arena.PathLength(Arena.Center(ZoneId.A_SITE), Arena.Center(ZoneId.B_SITE))
                    / (Cfg.RotationSeconds - Cfg.OrderReactSeconds);
        var orders = Enum.GetValues<OrderId>();
        var squad = SquadMovement.Default(Arena);

        for (var i = 0; i < 60; i++)
        {
            Give(squad, orders[i * 3 % orders.Length]);
            var frames = 1 + i * 37 % 140;
            for (var f = 0; f < frames; f++)
            {
                var before = squad.Bots.Select(b => b.Position).ToArray();
                SquadMovement.Advance(squad, Frame);
                for (var b = 0; b < before.Length; b++)
                    // Headroom for the arrival cap, which speeds up the longest trips.
                    Assert.True(Distance(before[b], squad.Bots[b].Position) <= speed * Frame * 1.5,
                        $"order {i} bot {b} jumped");
            }
        }
    }
}

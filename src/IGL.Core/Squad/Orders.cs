using System;
using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.Core.Squad;

public static class Orders
{
    private const double Epsilon = 1e-6;

    public static IReadOnlyList<BotPlan> Plan(OrderId order, SquadState squad, double at, ArenaGraph arena,
                                              Balance cfg)
    {
        var speed = Speed(order, arena, cfg);
        var departAt = at + cfg.OrderReactSeconds;
        var defaults = SquadMovement.Default(arena).Bots;
        var plans = new List<BotPlan>(squad.Bots.Count);

        foreach (var bot in squad.Bots)
        {
            var destination = DestinationFor(order, bot.Id, defaults);

            // A repeated order must not make a running bot stop and react again, or shouting the same
            // thing twice could turn an on-time rotation into a late one.
            if (bot.Destination == destination && bot.ArriveAt > at && bot.Path.Count > 1)
            {
                plans.Add(new BotPlan(bot.Id, destination, order, bot.Path, bot.DepartAt, bot.ArriveAt));
                continue;
            }

            var target = destination is { } zone ? arena.Center(zone) : arena.DefenderSpawn;
            var path = arena.Path(bot.Position, target);
            var length = arena.PathLength(bot.Position, target);

            if (length <= Epsilon)
            {
                // The earlier arrival is what earns the setup bonus. A bot ordered away that has not
                // left yet still holds that trip's future arrival, hence the cap at now.
                plans.Add(new BotPlan(bot.Id, destination, order, new[] { bot.Position }, departAt,
                    Math.Min(bot.ArriveAt, at)));
                continue;
            }

            // Capped so that an order given on time arrives by the hit even from the worst position.
            var arriveAt = Math.Min(departAt + length / speed, at + cfg.RotationSeconds);
            plans.Add(new BotPlan(bot.Id, destination, order, path, departAt, arriveAt));
        }

        return plans;
    }

    private static double Speed(OrderId order, ArenaGraph arena, Balance cfg) =>
        order == OrderId.PUSH_MID
            ? arena.PathLength(arena.DefenderSpawn, arena.Center(ZoneId.MID))
              / (cfg.PushMidSeconds - cfg.OrderReactSeconds)
            : arena.PathLength(arena.Center(ZoneId.A_SITE), arena.Center(ZoneId.B_SITE))
              / (cfg.RotationSeconds - cfg.OrderReactSeconds);

    private static ZoneId? DestinationFor(OrderId order, BotId bot, List<BotState> defaults) => order switch
    {
        OrderId.ROTATE_A => ZoneId.A_SITE,
        OrderId.ROTATE_B => ZoneId.B_SITE,
        OrderId.HOLD => defaults[(int)bot].Destination,
        OrderId.PUSH_MID => bot switch
        {
            BotId.Nova => ZoneId.A_SITE,
            BotId.Vale => ZoneId.B_SITE,
            _ => ZoneId.MID,
        },
        OrderId.FALL_BACK => null,
        _ => throw new ArgumentOutOfRangeException(nameof(order), order, "Unknown order"),
    };
}

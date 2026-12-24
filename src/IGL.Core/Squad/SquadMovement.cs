using System;
using System.Collections.Generic;
using IGL.Core.Arena;

namespace IGL.Core.Squad;

public static class SquadMovement
{
    // Indexed by BotId.
    private static readonly ZoneId[] DefaultZones = { ZoneId.A_SITE, ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE };

    public static SquadState Default(ArenaGraph arena)
    {
        var squad = new SquadState();
        for (var i = 0; i < DefaultZones.Length; i++)
        {
            var position = arena.Center(DefaultZones[i]);
            squad.Bots.Add(new BotState
            {
                Id = (BotId)i,
                Position = position,
                Destination = DefaultZones[i],
                Path = new[] { position },
            });
        }
        return squad;
    }

    public static void Apply(SquadState squad, IReadOnlyList<BotPlan> plans)
    {
        foreach (var plan in plans)
            foreach (var bot in squad.Bots)
            {
                if (bot.Id != plan.Bot) continue;
                bot.Destination = plan.Destination;
                bot.Order = plan.Order;
                bot.Path = plan.Path;
                bot.DepartAt = plan.DepartAt;
                bot.ArriveAt = plan.ArriveAt;
            }
    }

    public static void Advance(SquadState squad, double dt)
    {
        squad.Time += dt;
        foreach (var bot in squad.Bots)
        {
            if (bot.Path.Count == 0 || squad.Time <= bot.DepartAt) continue;
            var progress = squad.Time >= bot.ArriveAt
                ? 1
                : (squad.Time - bot.DepartAt) / (bot.ArriveAt - bot.DepartAt);
            bot.Position = PointAlong(bot.Path, progress);
        }
    }

    public static IReadOnlyList<double> ArrivalTimes(SquadState squad, ZoneId site)
    {
        var times = new List<double>();
        foreach (var bot in squad.Bots)
            if (bot.Destination == site) times.Add(bot.ArriveAt);
        return times;
    }

    private static ArenaPoint PointAlong(IReadOnlyList<ArenaPoint> path, double progress)
    {
        if (progress >= 1) return path[^1];

        var total = 0.0;
        for (var i = 1; i < path.Count; i++) total += Distance(path[i - 1], path[i]);

        var remaining = total * progress;
        for (var i = 1; i < path.Count; i++)
        {
            var a = path[i - 1];
            var b = path[i];
            var length = Distance(a, b);
            if (remaining <= length && length > 0)
            {
                var t = remaining / length;
                return new ArenaPoint(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            }
            remaining -= length;
        }
        return path[^1];
    }

    private static double Distance(ArenaPoint a, ArenaPoint b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

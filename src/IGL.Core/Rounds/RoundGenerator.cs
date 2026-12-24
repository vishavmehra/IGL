using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;

namespace IGL.Core.Rounds;

/// <summary>Writes a whole round up front, so the same seed always plays the same way.</summary>
public static class RoundGenerator
{
    public static RoundScript Generate(int index, DirectorParams p, IRng rng, ArenaGraph arena,
                                       IReadOnlyList<ZoneId> previousSites, Balance cfg)
    {
        ulong seed = (ulong)rng.Next(int.MaxValue);
        ZoneId site = PickSite(rng, previousSites, cfg);
        ZoneId approach = Pick(rng, arena.ApproachZones(site));

        var plan = new List<(ZoneId Zone, bool Friendly)>();
        for (int i = 0; i < cfg.PathRevealsPerRound[index]; i++)
        {
            plan.Add((approach, false));
        }

        for (int i = 0; i < cfg.LurkersPerRound[index]; i++)
        {
            InsertAnywhere(rng, plan, (Pick(rng, arena.LurkerZones), false));
        }

        // The friendly shows up where a rotation to the wrong site would look tempting.
        if (index + 1 >= cfg.FakeFromRound && rng.NextDouble() < p.FakeProbability)
        {
            InsertAnywhere(rng, plan, (Pick(rng, arena.ApproachZones(Other(site))), true));
        }

        // Gap is always longer than the reveal window, so reveals never overlap, in round 3 either.
        var reveals = new List<RevealEvent>(plan.Count);
        double lastEnemyAt = 0;
        foreach (var (zone, friendly) in plan)
        {
            double at = cfg.FirstRevealAt + (reveals.Count * p.Gap);
            reveals.Add(new RevealEvent(at, zone, 1 + rng.Next(p.MaxPerReveal), friendly, p.RevealWindow));
            if (!friendly)
            {
                lastEnemyAt = at;
            }
        }

        // Counted from the last enemy, so there is always time to call it and still rotate.
        double hitAt = lastEnemyAt + cfg.HitDelayAfterLastRevealMin
                       + (rng.NextDouble() * (cfg.HitDelayAfterLastRevealMax - cfg.HitDelayAfterLastRevealMin));
        return new RoundScript(index, reveals, site, hitAt, hitAt, seed);
    }

    private static ZoneId PickSite(IRng rng, IReadOnlyList<ZoneId> previousSites, Balance cfg)
    {
        ZoneId site = rng.Next(2) == 0 ? ZoneId.A_SITE : ZoneId.B_SITE;
        bool streakFull = previousSites.Count >= cfg.SameSiteMaxStreak
                          && previousSites.TakeLast(cfg.SameSiteMaxStreak).All(s => s == site);
        return streakFull ? Other(site) : site;
    }

    private static ZoneId Other(ZoneId site) => site == ZoneId.A_SITE ? ZoneId.B_SITE : ZoneId.A_SITE;

    private static ZoneId Pick(IRng rng, IReadOnlyList<ZoneId> zones) => zones[rng.Next(zones.Count)];

    private static void InsertAnywhere<T>(IRng rng, List<T> list, T item) => list.Insert(rng.Next(list.Count + 1), item);
}

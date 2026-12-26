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

        var plan = new List<(ZoneId Zone, bool Friendly, bool Lurker)>();
        for (int i = 0; i < cfg.PathRevealsPerRound[index]; i++)
        {
            plan.Add((Pick(rng, arena.ApproachZones(site)), false, false));
        }

        for (int i = 0; i < cfg.LurkersPerRound[index]; i++)
        {
            InsertAnywhere(rng, plan, (Pick(rng, arena.LurkerZones), false, true));
        }

        // The friendly shows up where a rotation to the wrong site would look tempting.
        if (index + 1 >= cfg.FakeFromRound && rng.NextDouble() < p.FakeProbability)
        {
            InsertAnywhere(rng, plan, (Pick(rng, arena.ApproachZones(Other(site))), true, false));
        }

        // Gap is always longer than the reveal window, so reveals never overlap, in round 3 either.
        var reveals = new List<RevealEvent>(plan.Count);
        double lastEnemyAt = 0;
        foreach (var (zone, friendly, lurker) in plan)
        {
            double at = cfg.FirstRevealAt + (reveals.Count * p.Gap);
            // A lurker is one player. The size is still rolled, so no later roll in the round moves.
            int count = 1 + rng.Next(p.MaxPerReveal);
            reveals.Add(new RevealEvent(at, zone, lurker ? 1 : count, friendly, p.RevealWindow));
            if (!friendly)
            {
                lastEnemyAt = at;
            }
        }

        // Counted from the last enemy, so there is always time to call it and still rotate.
        double hitAt = lastEnemyAt + cfg.HitDelayAfterLastRevealMin
                       + (rng.NextDouble() * (cfg.HitDelayAfterLastRevealMax - cfg.HitDelayAfterLastRevealMin));
        if (index == 1)
        {
            EnsureGroup(rng, reveals, arena.ApproachZones(site), cfg);
        }

        return new RoundScript(index, reveals, site, hitAt, hitAt, seed);
    }

    // Drawn after everything else, so it shifts no other roll in the round.
    private static void EnsureGroup(IRng rng, List<RevealEvent> reveals, IReadOnlyList<ZoneId> approach, Balance cfg)
    {
        int[] push = Enumerable.Range(0, reveals.Count)
            .Where(i => !reveals[i].Friendly && approach.Contains(reveals[i].Zone)).ToArray();
        if (push.Any(i => reveals[i].Count >= cfg.Round2MinGroup))
        {
            return;
        }

        int chosen = push[rng.Next(push.Length)];
        reveals[chosen] = reveals[chosen] with { Count = cfg.Round2MinGroup };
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

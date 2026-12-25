using System;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;

namespace IGL.Core.Rules;

public static class FightModel
{
    public static int CountAttackers(RoundScript script, ArenaGraph arena, Balance cfg)
    {
        // Lurkers and friendlies are not part of the push, so only the hit path counts.
        var approach = arena.ApproachZones(script.HitSite);
        int attackers = script.Reveals
            .Where(r => !r.Friendly && (r.Zone == script.HitSite || approach.Contains(r.Zone)))
            .Sum(r => r.Count);
        return Math.Max(attackers, cfg.MinAttackers);
    }

    public static double PWin(FightInput input, Balance cfg)
    {
        int present = Present(input);
        bool ordered = input.CorrectOrderAt is not null;
        bool late = input.CorrectOrderAt > input.HitAt - cfg.RotationSeconds;
        bool retake = input.Retakers > 0;
        bool setup = ordered && present > 0
            && input.DefenderArrivals.All(a => a > input.HitAt || a <= input.HitAt - cfg.SetupLeadSeconds);

        double p = cfg.FightBase
            + cfg.FightPerBodyDiff * (present - input.Attackers)
            + (setup ? cfg.FightSetupBonus : 0)
            - (late ? cfg.FightLatePenalty : 0)
            - (retake ? cfg.FightRetakePenalty : 0)
            + Math.Min(cfg.FightInfoCap, cfg.FightInfoPerCall * input.CorrectCalls);
        p = Math.Clamp(p, cfg.PWinMin, cfg.PWinMax);

        // First-round promise: a newcomer who reacts in time should see it pay off.
        return input.RoundIndex == 0 && ordered && !late ? Math.Max(p, cfg.RoundOnePWinFloor) : p;
    }

    public static FightOutcome Resolve(FightInput input, IRng rng, Balance cfg)
    {
        double p = PWin(input, cfg);
        bool won = rng.NextDouble() < p;
        bool mercy = !won
            && input.SkillEstimate < cfg.MercySkillThreshold
            && input.MercyRerollsLeft > 0
            && input.CorrectOrderAt is not null;
        if (mercy)
            won = rng.NextDouble() < p;

        return new FightOutcome(won, p, Present(input), mercy);
    }

    // A retaking squad was never at the site for the hit, but all of it comes back to fight.
    private static int Present(FightInput input) =>
        input.Retakers > 0 ? input.Retakers : input.DefenderArrivals.Count(a => a <= input.HitAt);
}

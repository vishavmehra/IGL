using System;
using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Core.Rounds;

/// <summary>
/// Turns how well the player is doing into the next round's difficulty. Levers are only read when a round
/// is generated, so nothing changes while a reveal is on screen.
/// </summary>
public static class Director
{
    public static DirectorState Update(DirectorState s, CallRecord c, Balance cfg)
    {
        // Calling at nothing says nothing about reading reveals; SpamGuard deals with it.
        if (c.Verdict == CallVerdict.NoTarget)
        {
            return s;
        }

        // A fast wrong call is not skill, so only calls that found the enemy move the reaction average.
        bool onTarget = c.Verdict is CallVerdict.Correct or CallVerdict.Adjacent;
        return WithSkill(s with
        {
            EmaAccuracy = Ema(s.EmaAccuracy, c.Verdict == CallVerdict.Correct ? 1 : 0, cfg),
            EmaReaction = onTarget ? Ema(s.EmaReaction, c.ReactionSec, cfg) : s.EmaReaction,
            Samples = s.Samples + 1,
        }, cfg);
    }

    public static DirectorState RecordOrder(DirectorState s, bool correctOnTime, Balance cfg) =>
        WithSkill(s with
        {
            OrdersGiven = s.OrdersGiven + 1,
            OrdersOnTime = s.OrdersOnTime + (correctOnTime ? 1 : 0),
        }, cfg);

    public static DirectorParams Params(DirectorState s, int roundIndex, Balance cfg)
    {
        // Round 1 is always the easiest one: a first-time player must get to succeed.
        if (roundIndex == 0)
        {
            return new DirectorParams(cfg.RevealWindowMax, cfg.GapMax, 1, 0);
        }

        double skill = s.SkillEstimate;
        // Equal shares of the skill range per group size, so the largest one does not need a perfect score.
        int group = Math.Min(cfg.MaxSilhouettesPerReveal,
            1 + (int)Math.Floor(cfg.MaxSilhouettesPerReveal * skill));
        // Round 2 teaches counting, so even a newcomer must be able to meet a group there.
        if (roundIndex == 1)
        {
            group = Math.Max(group, cfg.Round2MinGroup);
        }

        // The finale flashes shorter. Scaling only the room above the minimum keeps it shorter than
        // round 2 at any skill, without ever going under the shortest window a player can read.
        double window = Lerp(cfg.RevealWindowMax, cfg.RevealWindowMin, skill);
        if (roundIndex >= 2)
        {
            window = Lerp(cfg.RevealWindowMin, window, cfg.RoundThreeWindowFactor);
        }

        return new DirectorParams(
            window,
            Lerp(cfg.GapMax, cfg.GapMin, skill),
            group,
            roundIndex + 1 < cfg.FakeFromRound ? 0 : Lerp(cfg.FakePMin, cfg.FakePMax, skill));
    }

    private static DirectorState WithSkill(DirectorState s, Balance cfg)
    {
        double reaction = Math.Clamp(
            (cfg.ReactionSkillSlow - s.EmaReaction) / (cfg.ReactionSkillSlow - cfg.ReactionSkillFast), 0, 1);
        double orders = s.OrdersGiven == 0 ? 0 : (double)s.OrdersOnTime / s.OrdersGiven;
        double skill = cfg.SkillWeightReaction * reaction
                       + cfg.SkillWeightAccuracy * s.EmaAccuracy
                       + cfg.SkillWeightOrders * orders;
        return s with { SkillEstimate = Math.Clamp(skill, 0, 1) };
    }

    private static double Ema(double old, double sample, Balance cfg) =>
        ((1 - cfg.EmaAlpha) * old) + (cfg.EmaAlpha * sample);

    private static double Lerp(double from, double to, double t) => from + ((to - from) * t);
}

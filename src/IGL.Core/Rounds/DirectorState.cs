using IGL.Core.Config;

namespace IGL.Core.Rounds;

public sealed record DirectorState
{
    public double SkillEstimate { get; init; }
    public double EmaReaction { get; init; }
    public double EmaAccuracy { get; init; }
    public int Samples { get; init; }
    public int OrdersGiven { get; init; }
    public int OrdersOnTime { get; init; }

    public static DirectorState Initial(Balance cfg)
    {
        double reactionScore = System.Math.Clamp(
            (cfg.ReactionSkillSlow - cfg.EmaReactionStart) / (cfg.ReactionSkillSlow - cfg.ReactionSkillFast), 0, 1);
        return new DirectorState
        {
            EmaReaction = cfg.EmaReactionStart,
            EmaAccuracy = cfg.EmaAccuracyStart,
            SkillEstimate = cfg.SkillWeightReaction * reactionScore + cfg.SkillWeightAccuracy * cfg.EmaAccuracyStart,
        };
    }
}

using System;

namespace IGL.Core.Squad;

/// <summary>Per-bot priority: engage, else move along the path, else hold.</summary>
public static class BehaviourTree
{
    public static BotActivity Evaluate(BotState bot, double time, bool enemiesInRange) =>
        throw new NotImplementedException();
}

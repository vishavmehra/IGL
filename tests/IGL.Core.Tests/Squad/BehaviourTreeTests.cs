using IGL.Core.Squad;

namespace IGL.Core.Tests.Squad;

public class BehaviourTreeTests
{
    [Theory]
    [InlineData(1.0, false, BotActivity.Moving)]
    [InlineData(2.0, false, BotActivity.Holding)]
    [InlineData(3.0, false, BotActivity.Holding)]
    [InlineData(1.0, true, BotActivity.Engaging)]
    [InlineData(3.0, true, BotActivity.Engaging)]
    public void Evaluate_TimeAndEnemies_PicksByPriority(double time, bool enemies, BotActivity expected)
    {
        var bot = new BotState { ArriveAt = 2 };

        Assert.Equal(expected, BehaviourTree.Evaluate(bot, time, enemies));
    }
}

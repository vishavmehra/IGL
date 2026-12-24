using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Tests.Helpers;

namespace IGL.Core.Tests.Rules;

public class FightModelAttackerTests
{
    private static readonly Balance Cfg = new();
    private static readonly ArenaGraph Arena = new();

    [Fact]
    public void CountAttackers_SumsOnlyEnemiesOnTheHitPath()
    {
        var script = new ScriptBuilder().Hit(ZoneId.B_SITE, 20)
            .Reveal(2.5, ZoneId.B_MAIN, 3).Reveal(5, ZoneId.VENT, 2).Reveal(7, ZoneId.B_SITE, 1)
            .Reveal(8, ZoneId.MID, 3)                      // lurker
            .Reveal(9, ZoneId.A_LONG, 3)                   // other site
            .Reveal(10, ZoneId.VENT, 3, friendly: true)
            .Build();

        Assert.Equal(6, FightModel.CountAttackers(script, Arena, Cfg));
    }

    [Fact]
    public void CountAttackers_SmallPush_IsRaisedToMinimum()
    {
        var script = new ScriptBuilder().Hit(ZoneId.A_SITE, 20).Reveal(2.5, ZoneId.A_SHORT).Build();

        Assert.Equal(2, FightModel.CountAttackers(script, Arena, Cfg));
    }
}

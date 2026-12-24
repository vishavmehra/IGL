using System;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;

namespace IGL.Core.Rules;

public static class FightModel
{
    public static int CountAttackers(RoundScript script, ArenaGraph arena, Balance cfg) =>
        throw new NotImplementedException();

    public static double PWin(FightInput input, Balance cfg) => throw new NotImplementedException();

    public static FightOutcome Resolve(FightInput input, IRng rng, Balance cfg) => throw new NotImplementedException();
}

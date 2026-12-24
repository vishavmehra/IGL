using System;
using System.Collections.Generic;
using IGL.Core.Arena;

namespace IGL.Core.Squad;

public static class SquadMovement
{
    public static SquadState Default(ArenaGraph arena) => throw new NotImplementedException();

    public static void Apply(SquadState squad, IReadOnlyList<BotPlan> plans) => throw new NotImplementedException();

    public static void Advance(SquadState squad, double dt) => throw new NotImplementedException();

    public static IReadOnlyList<double> ArrivalTimes(SquadState squad, ZoneId site) =>
        throw new NotImplementedException();
}

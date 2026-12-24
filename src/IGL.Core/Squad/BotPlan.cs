using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Voice;

namespace IGL.Core.Squad;

public sealed record BotPlan(BotId Bot, ZoneId? Destination, OrderId Order, IReadOnlyList<ArenaPoint> Path,
                             double DepartAt, double ArriveAt);

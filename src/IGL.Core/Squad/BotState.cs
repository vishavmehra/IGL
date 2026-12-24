using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Voice;

namespace IGL.Core.Squad;

public sealed class BotState
{
    public BotId Id;
    public ArenaPoint Position;
    public ZoneId? Destination;     // null = defender spawn
    public OrderId? Order;
    public IReadOnlyList<ArenaPoint> Path = new List<ArenaPoint>();
    public double DepartAt;
    public double ArriveAt;
}

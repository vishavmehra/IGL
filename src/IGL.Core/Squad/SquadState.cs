using System.Collections.Generic;

namespace IGL.Core.Squad;

public sealed class SquadState
{
    public double Time;             // logic seconds, advanced by SquadMovement.Advance
    public List<BotState> Bots = new();
}

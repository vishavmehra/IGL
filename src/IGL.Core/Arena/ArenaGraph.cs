using System;
using System.Collections.Generic;

namespace IGL.Core.Arena;

/// <summary>Zones, adjacency and the waypoint graph of Skyport. Immutable after construction.</summary>
public sealed class ArenaGraph
{
    public ArenaPoint DefenderSpawn => throw new NotImplementedException();

    public IReadOnlyList<ZoneId> LurkerZones => throw new NotImplementedException();

    public bool AreAdjacent(ZoneId a, ZoneId b) => throw new NotImplementedException();

    public IReadOnlyList<ZoneId> Neighbours(ZoneId zone) => throw new NotImplementedException();

    public ArenaPoint Center(ZoneId zone) => throw new NotImplementedException();

    public IReadOnlyList<ZoneId> ApproachZones(ZoneId site) => throw new NotImplementedException();

    public IReadOnlyList<ArenaPoint> Path(ArenaPoint from, ArenaPoint to) => throw new NotImplementedException();

    public double PathLength(ArenaPoint from, ArenaPoint to) => throw new NotImplementedException();
}

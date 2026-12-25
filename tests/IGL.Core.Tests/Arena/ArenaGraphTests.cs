using IGL.Core.Arena;

namespace IGL.Core.Tests.Arena;

public class ArenaGraphTests
{
    private static readonly ArenaGraph Graph = new();
    private static readonly ZoneId[] Zones = Enum.GetValues<ZoneId>();

    private static readonly (ZoneId, ZoneId)[] Expected =
    {
        (ZoneId.A_LONG, ZoneId.A_SITE), (ZoneId.A_SHORT, ZoneId.A_SITE), (ZoneId.A_SHORT, ZoneId.MID),
        (ZoneId.MID, ZoneId.TOWER), (ZoneId.MID, ZoneId.GARDEN), (ZoneId.GARDEN, ZoneId.B_SITE),
        (ZoneId.B_MAIN, ZoneId.B_SITE), (ZoneId.VENT, ZoneId.B_SITE), (ZoneId.GARDEN, ZoneId.VENT),
    };

    private static IEnumerable<ArenaPoint> Places() => Zones.Select(Graph.Center).Append(Graph.DefenderSpawn);

    private static double Distance(ArenaPoint a, ArenaPoint b) => Math.Sqrt(
        Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static double Length(IReadOnlyList<ArenaPoint> path) =>
        path.Zip(path.Skip(1), Distance).Sum();

    // A segment is walkable when both ends lie on one authored edge.
    private static bool OnOneEdge(ArenaPoint a, ArenaPoint b)
    {
        var edges = Expected.Select(e => (Graph.Center(e.Item1), Graph.Center(e.Item2))).Concat(
            new[] { ZoneId.A_SITE, ZoneId.MID, ZoneId.B_SITE }.Select(z => (Graph.DefenderSpawn, Graph.Center(z))));
        return edges.Any(e => On(a, e.Item1, e.Item2) && On(b, e.Item1, e.Item2));
    }

    private static bool On(ArenaPoint p, ArenaPoint a, ArenaPoint b) =>
        Math.Abs(Distance(a, p) + Distance(p, b) - Distance(a, b)) < 1e-6;

    [Fact]
    public void AreAdjacent_AllPairs_MatchesContractAndIsSymmetric()
    {
        foreach (var a in Zones)
            foreach (var b in Zones)
            {
                var expected = Expected.Contains((a, b)) || Expected.Contains((b, a));
                Assert.Equal(expected, Graph.AreAdjacent(a, b));
                Assert.Equal(Graph.AreAdjacent(a, b), Graph.AreAdjacent(b, a));
            }
    }

    [Fact]
    public void Neighbours_EveryZone_ListsAdjacentZonesInEnumOrder()
    {
        foreach (var zone in Zones)
            Assert.Equal(Zones.Where(other => Graph.AreAdjacent(zone, other)), Graph.Neighbours(zone));
    }

    [Fact]
    public void Center_EveryZone_MatchesLayoutSpec()
    {
        var expected = new[]
        {
            (330, 250), (560, 470), (380, 690), (960, 560), (960, 250),
            (1290, 560), (1590, 250), (1540, 690), (1760, 500),
        };
        Assert.Equal(expected.Select(p => new ArenaPoint(p.Item1, p.Item2)), Zones.Select(Graph.Center));
        Assert.Equal(new ArenaPoint(960, 980), Graph.DefenderSpawn);
    }

    [Fact]
    public void ApproachZones_Sites_ReturnBothApproaches()
    {
        Assert.Equal(new[] { ZoneId.A_LONG, ZoneId.A_SHORT }, Graph.ApproachZones(ZoneId.A_SITE));
        Assert.Equal(new[] { ZoneId.B_MAIN, ZoneId.VENT }, Graph.ApproachZones(ZoneId.B_SITE));
        Assert.Throws<ArgumentOutOfRangeException>(() => Graph.ApproachZones(ZoneId.MID));
        Assert.Equal(new[] { ZoneId.MID, ZoneId.TOWER, ZoneId.GARDEN }, Graph.LurkerZones);
    }

    [Fact]
    public void Path_BetweenAllPlaces_IsWalkableAndReversible()
    {
        foreach (var from in Places())
            foreach (var to in Places())
            {
                var path = Graph.Path(from, to);

                Assert.Equal(from, path[0]);
                Assert.Equal(to, path[^1]);
                for (var i = 1; i < path.Count; i++)
                    Assert.True(OnOneEdge(path[i - 1], path[i]), $"{path[i - 1]} -> {path[i]} leaves the graph");
                Assert.Equal(Length(path), Graph.PathLength(from, to), 6);
                Assert.Equal(Graph.PathLength(from, to), Graph.PathLength(to, from), 6);
                if (from == to) Assert.Single(path);
            }
    }

    [Fact]
    public void Path_FromMidEdge_DoesNotBacktrackToANode()
    {
        var from = new ArenaPoint(760, 515);    // halfway A_SHORT -> MID
        var mid = Graph.Center(ZoneId.MID);

        Assert.Equal(new[] { from, mid }, Graph.Path(from, mid));
    }

    [Fact]
    public void Path_BothEndsOnOneEdge_IsStraight()
    {
        var from = new ArenaPoint(660, 492.5);
        var to = new ArenaPoint(860, 537.5);

        Assert.Equal(new[] { from, to }, Graph.Path(from, to));
    }

    [Fact]
    public void Path_FromOffGraphPoint_StillReachesTarget()
    {
        var from = new ArenaPoint(50, 1000);

        var path = Graph.Path(from, Graph.Center(ZoneId.VENT));

        Assert.Equal(from, path[0]);
        Assert.Equal(Graph.Center(ZoneId.VENT), path[^1]);
    }
}

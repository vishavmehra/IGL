using System;
using System.Collections.Generic;

namespace IGL.Core.Arena;

/// <summary>Zones, adjacency and the waypoint graph of Skyport. Immutable after construction.</summary>
public sealed class ArenaGraph
{
    private const double Epsilon = 1e-6;

    // Indexed by ZoneId; authored from the arena layout, so not a tunable number.
    private static readonly ArenaPoint[] Centers =
    {
        new(330, 250), new(560, 470), new(380, 690), new(960, 560), new(960, 250),
        new(1290, 560), new(1590, 250), new(1540, 690), new(1760, 500),
    };

    private static readonly (ZoneId, ZoneId)[] Adjacency =
    {
        (ZoneId.A_LONG, ZoneId.A_SITE), (ZoneId.A_SHORT, ZoneId.A_SITE), (ZoneId.A_SHORT, ZoneId.MID),
        (ZoneId.MID, ZoneId.TOWER), (ZoneId.MID, ZoneId.GARDEN), (ZoneId.GARDEN, ZoneId.B_SITE),
        (ZoneId.B_MAIN, ZoneId.B_SITE), (ZoneId.VENT, ZoneId.B_SITE), (ZoneId.GARDEN, ZoneId.VENT),
    };

    // Spawn is walkable but is not a callout zone, so it links into the graph without being adjacent.
    private static readonly ZoneId[] SpawnLinks = { ZoneId.A_SITE, ZoneId.MID, ZoneId.B_SITE };

    private static readonly IReadOnlyList<ZoneId> Lurkers =
        Array.AsReadOnly(new[] { ZoneId.MID, ZoneId.TOWER, ZoneId.GARDEN });

    private static readonly IReadOnlyList<ZoneId> ApproachA =
        Array.AsReadOnly(new[] { ZoneId.A_LONG, ZoneId.A_SHORT });

    private static readonly IReadOnlyList<ZoneId> ApproachB =
        Array.AsReadOnly(new[] { ZoneId.B_MAIN, ZoneId.VENT });

    private readonly IReadOnlyList<ZoneId>[] _neighbours;
    private readonly ArenaPoint[] _nodes;
    private readonly (int A, int B)[] _edges;

    public ArenaGraph()
    {
        _nodes = new ArenaPoint[Centers.Length + 1];
        Centers.CopyTo(_nodes, 0);
        _nodes[Centers.Length] = DefenderSpawn;

        var edges = new List<(int, int)>();
        foreach (var (a, b) in Adjacency) edges.Add(((int)a, (int)b));
        foreach (var zone in SpawnLinks) edges.Add((Centers.Length, (int)zone));
        _edges = edges.ToArray();

        _neighbours = new IReadOnlyList<ZoneId>[Centers.Length];
        for (var i = 0; i < Centers.Length; i++)
        {
            var list = new List<ZoneId>();
            for (var j = 0; j < Centers.Length; j++)
                if (AreAdjacent((ZoneId)i, (ZoneId)j)) list.Add((ZoneId)j);
            _neighbours[i] = list.AsReadOnly();
        }
    }

    public ArenaPoint DefenderSpawn => new(960, 980);

    public IReadOnlyList<ZoneId> LurkerZones => Lurkers;

    public bool AreAdjacent(ZoneId a, ZoneId b)
    {
        foreach (var (x, y) in Adjacency)
            if ((x == a && y == b) || (x == b && y == a)) return true;
        return false;
    }

    public IReadOnlyList<ZoneId> Neighbours(ZoneId zone) => _neighbours[(int)zone];

    public ArenaPoint Center(ZoneId zone) => Centers[(int)zone];

    public IReadOnlyList<ZoneId> ApproachZones(ZoneId site) => site switch
    {
        ZoneId.A_SITE => ApproachA,
        ZoneId.B_SITE => ApproachB,
        _ => throw new ArgumentOutOfRangeException(nameof(site), site, "Not a site"),
    };

    /// <summary>
    /// Shortest walk along the graph. Ends may be anywhere (a bot re-ordered mid-move is between nodes):
    /// each joins the graph at its closest point on the closest edge.
    /// </summary>
    public IReadOnlyList<ArenaPoint> Path(ArenaPoint from, ArenaPoint to)
    {
        var start = _nodes.Length;
        var goal = start + 1;
        var points = new ArenaPoint[goal + 1];
        _nodes.CopyTo(points, 0);
        points[start] = Project(from, out var fromEdge);
        points[goal] = Project(to, out var toEdge);

        var links = new List<(int A, int B)>(_edges)
        {
            (start, _edges[fromEdge].A), (start, _edges[fromEdge].B),
            (goal, _edges[toEdge].A), (goal, _edges[toEdge].B),
        };
        if (fromEdge == toEdge) links.Add((start, goal));

        var previous = ShortestTree(points, links, start);
        var reversed = new List<ArenaPoint> { to };
        for (var i = goal; i >= 0; i = previous[i]) reversed.Add(points[i]);
        reversed.Add(from);
        reversed.Reverse();

        var path = new List<ArenaPoint> { reversed[0] };
        for (var i = 1; i < reversed.Count; i++)
            if (Distance(path[^1], reversed[i]) > Epsilon) path.Add(reversed[i]);
        // Both ends must be reported exactly, even when they are within rounding of a waypoint.
        if (path.Count > 1) path[^1] = to;
        else if (from != to) path.Add(to);
        return path;
    }

    public double PathLength(ArenaPoint from, ArenaPoint to)
    {
        var path = Path(from, to);
        var total = 0.0;
        for (var i = 1; i < path.Count; i++) total += Distance(path[i - 1], path[i]);
        return total;
    }

    private static double Distance(ArenaPoint a, ArenaPoint b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private ArenaPoint Project(ArenaPoint p, out int edge)
    {
        var best = p;
        var bestDistance = double.MaxValue;
        edge = 0;
        for (var i = 0; i < _edges.Length; i++)
        {
            var a = _nodes[_edges[i].A];
            var b = _nodes[_edges[i].B];
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy), 0, 1);
            var candidate = new ArenaPoint(a.X + t * dx, a.Y + t * dy);
            var distance = Distance(p, candidate);
            if (distance >= bestDistance) continue;
            best = candidate;
            bestDistance = distance;
            edge = i;
        }
        return best;
    }

    // Dijkstra over a dozen nodes; arrays and index order keep ties deterministic.
    private static int[] ShortestTree(ArenaPoint[] points, List<(int A, int B)> links, int start)
    {
        var distance = new double[points.Length];
        var previous = new int[points.Length];
        var done = new bool[points.Length];
        Array.Fill(distance, double.MaxValue);
        Array.Fill(previous, -1);
        distance[start] = 0;

        while (true)
        {
            var node = -1;
            for (var i = 0; i < points.Length; i++)
                if (!done[i] && distance[i] < double.MaxValue && (node < 0 || distance[i] < distance[node]))
                    node = i;
            if (node < 0) return previous;
            done[node] = true;

            foreach (var (a, b) in links)
            {
                var other = a == node ? b : b == node ? a : -1;
                if (other < 0 || done[other]) continue;
                var candidate = distance[node] + Distance(points[node], points[other]);
                if (candidate >= distance[other]) continue;
                distance[other] = candidate;
                previous[other] = node;
            }
        }
    }
}

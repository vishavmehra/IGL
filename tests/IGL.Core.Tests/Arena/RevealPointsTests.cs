using IGL.Core.Arena;
using IGL.Core.Config;

namespace IGL.Core.Tests.Arena;

public class RevealPointsTests
{
    private static readonly ArenaGraph Graph = new();
    private static readonly ZoneId[] Zones = Enum.GetValues<ZoneId>();

    private static double Distance(ArenaPoint a, ArenaPoint b) => Math.Sqrt(
        Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    [Fact]
    public void For_EveryZone_HasEnoughDistinctPoints()
    {
        var needed = new Balance().MaxSilhouettesPerReveal;
        foreach (var zone in Zones)
        {
            var points = RevealPoints.For(zone);
            Assert.True(points.Count >= needed, $"{zone} has {points.Count}");
            for (var i = 0; i < points.Count; i++)
                for (var j = i + 1; j < points.Count; j++)
                    Assert.True(Distance(points[i], points[j]) >= 40, $"{zone} {i}/{j} overlap");
        }
    }

    // Core has no polygons, so "inside" means near the centre and unambiguously nearer to it than to any other.
    [Fact]
    public void For_EveryPoint_BelongsOnlyToItsZone()
    {
        foreach (var zone in Zones)
            foreach (var point in RevealPoints.For(zone))
            {
                var own = Distance(point, Graph.Center(zone));
                Assert.True(own <= 150, $"{zone} {point} is far from its centre");
                foreach (var other in Zones.Where(z => z != zone))
                    Assert.True(Distance(point, Graph.Center(other)) - own >= 50, $"{zone} {point} near {other}");
            }
    }
}

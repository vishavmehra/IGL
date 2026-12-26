using Godot;
using IGL.Core.Arena;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>Where the marks of a call stand, known before it happens so that room can be kept for them.</summary>
internal static class ImpactMarks
{
    private const float PointsAside = 196f;

    /// <summary>The points of a correct call: beside the figures, away from the count badge.</summary>
    public static Vector2 Points(SkyStage stage, ZoneId zone)
    {
        var plane = ArenaLayout.ToGodot(RevealPoints.For(zone)[0]);
        var at = stage.ScreenOf(plane, 0.45f);
        var outward = plane.X > 960f ? 1f : -1f;

        // TOWER has names on both outer sides, so its points go past the badge; at an edge they go above.
        var side = zone == ZoneId.TOWER ? -outward * (PointsAside + 135f) : outward * PointsAside;
        var spot = at + new Vector2(side, 0f);
        return spot.X is > 1855f or < 100f ? at + new Vector2(0, -150f) : spot;
    }

    /// <summary>The tick of a correct call: in front of the figures, never on one.</summary>
    public static Vector2 Tick(SkyStage stage, ZoneId zone)
    {
        var plane = ArenaLayout.ToGodot(RevealPoints.For(zone)[0]);
        var at = stage.ScreenOf(plane, 0.45f);

        // VENT stacks its figures front to back, so there the tick goes outwards instead.
        return zone == ZoneId.VENT ? at + new Vector2(70, 20) : at + new Vector2(0, 72);
    }
}

using Godot;
using IGL.Core.Arena;

namespace IGL.Game.Views;

/// <summary>Authored zone shapes around the centres in assets.md 6. Presentation only.</summary>
internal static class ArenaLayout
{
    internal readonly record struct Shape(Vector2[] Outline, Vector2 Label, int FontSize, bool Site);

    // Indexed by ZoneId.
    public static readonly Shape[] Zones =
    {
        new(Poly(240, 120, 420, 120, 420, 540, 240, 540), new(330, 160), 34, false),
        new(Poly(440, 590, 440, 510, 575, 350, 700, 350, 700, 450, 640, 590), new(550, 572), 30, false),
        new(Poly(210, 590, 550, 590, 550, 845, 210, 845), new(380, 636), 52, true),
        new(Poly(850, 400, 1070, 400, 1070, 700, 850, 700), new(960, 445), 40, false),
        new(Poly(860, 140, 1060, 140, 1060, 350, 860, 350), new(960, 195), 34, false),
        new(Poly(1180, 490, 1260, 450, 1370, 470, 1400, 540, 1356, 585, 1356, 670, 1270, 695, 1180, 650, 1160, 560),
            new(1288, 515), 32, false),
        new(Poly(1500, 120, 1680, 120, 1680, 540, 1500, 540), new(1590, 160), 34, false),
        new(Poly(1382, 590, 1712, 590, 1712, 845, 1382, 845), new(1540, 636), 52, true),
        new(Poly(1722, 410, 1800, 410, 1800, 650, 1722, 650), new(1761, 385), 30, false),
    };

    public static Vector2 ToGodot(ArenaPoint p) => new((float)p.X, (float)p.Y);

    private static Vector2[] Poly(params float[] xy)
    {
        var points = new Vector2[xy.Length / 2];
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = new Vector2(xy[2 * i], xy[(2 * i) + 1]);
        }

        return points;
    }
}

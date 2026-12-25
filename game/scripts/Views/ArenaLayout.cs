using Godot;
using IGL.Core.Arena;

namespace IGL.Game.Views;

/// <summary>Authored zone shapes around the centres in assets.md 6. Presentation only.</summary>
internal static class ArenaLayout
{
    /// <summary>Label is a plane point; Lift raises the name above the deck, in 3D units.</summary>
    internal readonly record struct Shape(Vector2[] Outline, Vector2 Label, float Lift, int FontSize, bool Site);

    // Indexed by ZoneId.
    public static readonly Shape[] Zones =
    {
        new(Poly(240, 120, 420, 120, 420, 540, 240, 540), new(330, 140), 0.55f, 46, false),
        new(Poly(440, 590, 440, 510, 575, 350, 700, 350, 700, 450, 640, 590), new(700, 335), 0.45f, 40, false),
        new(Poly(210, 590, 550, 590, 550, 845, 210, 845), new(318, 852), -0.42f, 68, true),
        new(Poly(850, 400, 1070, 400, 1070, 700, 850, 700), new(960, 418), 0.45f, 52, false),
        new(Poly(860, 140, 1060, 140, 1060, 350, 860, 350), new(782, 215), 0.6f, 46, false),
        new(Poly(1180, 490, 1260, 450, 1370, 470, 1400, 540, 1356, 585, 1356, 670, 1270, 695, 1180, 650, 1160, 560),
            new(1288, 462), 0.6f, 42, false),
        new(Poly(1500, 120, 1680, 120, 1680, 540, 1500, 540), new(1590, 140), 0.55f, 46, false),
        new(Poly(1382, 590, 1712, 590, 1712, 845, 1382, 845), new(1602, 852), -0.42f, 68, true),
        new(Poly(1722, 410, 1800, 410, 1800, 650, 1722, 650), new(1761, 374), 0.8f, 40, false),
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

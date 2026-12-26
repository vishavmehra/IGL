using Godot;

namespace IGL.Game.Views;

/// <summary>Shapes drawn in code. Each meaning has its own shape, so it survives colour blindness.</summary>
public static class Icons
{
    /// <summary>A microphone struck through; size is about half its height.</summary>
    public static void MutedMic(CanvasItem canvas, Vector2 centre, float size, Color colour)
    {
        float w = size * 0.28f;
        float line = size * 0.16f;
        canvas.DrawLine(centre + new Vector2(0, -size * 0.65f), centre + new Vector2(0, -size * 0.05f), colour, w * 2, true);
        canvas.DrawCircle(centre + new Vector2(0, -size * 0.65f), w, colour);
        canvas.DrawCircle(centre + new Vector2(0, -size * 0.05f), w, colour);
        canvas.DrawArc(centre + new Vector2(0, -size * 0.05f), size * 0.58f, 0, Mathf.Pi, 24, colour, line, true);
        canvas.DrawLine(centre + new Vector2(0, size * 0.53f), centre + new Vector2(0, size), colour, line, true);
        canvas.DrawLine(centre + new Vector2(-size * 0.8f, -size * 0.85f), centre + new Vector2(size * 0.8f, size * 0.85f), colour, line * 1.4f, true);
    }

    /// <summary>Points down, the same shape as the arena's marker: the briefing teaches this symbol.</summary>
    public static void Enemy(CanvasItem canvas, Vector2 at, float size)
    {
        Vector2[] tri = { at + new Vector2(-size, -size * 0.85f), at + new Vector2(size, -size * 0.85f), at + new Vector2(0, size * 1.05f) };
        canvas.DrawColoredPolygon(tri, Palette.SignalRed);
        canvas.DrawPolyline(new[] { tri[0], tri[1], tri[2], tri[0] }, Palette.CloudWhite, Mathf.Max(2, size / 8), true);
    }

    public static void Friendly(CanvasItem canvas, Vector2 at, float size)
    {
        canvas.DrawCircle(at, size, Palette.SkyBlue);
        canvas.DrawPolyline(new[] { at + new Vector2(-size * 0.5f, size * 0.2f), at + new Vector2(0, -size * 0.4f), at + new Vector2(size * 0.5f, size * 0.2f) },
            Palette.CloudWhite, Mathf.Max(3, size / 5), true);
    }

    public static void Check(CanvasItem canvas, Vector2 at, float size, Color colour) =>
        canvas.DrawPolyline(new[] { at + new Vector2(-size, 0), at + new Vector2(-size * 0.3f, size * 0.7f), at + new Vector2(size, -size * 0.7f) },
            colour, size * 0.35f, true);

    /// <summary>A chevron pointing up (direction -1) or down (+1).</summary>
    public static void Chevron(CanvasItem canvas, Vector2 at, float size, int direction, Color colour) =>
        canvas.DrawPolyline(new[] { at + new Vector2(-size, -size * 0.5f * direction), at + new Vector2(0, size * 0.5f * direction), at + new Vector2(size, -size * 0.5f * direction) },
            colour, size * 0.3f, true);

    public static void Arrow(CanvasItem canvas, Vector2 from, Vector2 to, float thickness, Color colour)
    {
        Vector2 dir = (to - from).Normalized();
        Vector2 side = dir.Orthogonal() * thickness * 1.6f;
        Vector2 neck = to - dir * thickness * 2.4f;
        canvas.DrawLine(from, neck, colour, thickness);
        canvas.DrawColoredPolygon(new[] { to, neck + side, neck - side }, colour);
    }

    public static void Shield(CanvasItem canvas, Vector2 at, float size, Color colour)
    {
        Vector2[] shape =
        {
            at + new Vector2(-size, -size), at + new Vector2(size, -size), at + new Vector2(size, size * 0.1f),
            at + new Vector2(0, size * 1.15f), at + new Vector2(-size, size * 0.1f),
        };
        canvas.DrawColoredPolygon(shape, ScreenKit.Fade(colour, 0.25f));
        canvas.DrawPolyline(new[] { shape[0], shape[1], shape[2], shape[3], shape[4], shape[0] }, colour, size * 0.16f, true);
    }

    public static void Crosshair(CanvasItem canvas, Vector2 at, float size, Color colour)
    {
        canvas.DrawArc(at, size * 0.7f, 0, Mathf.Tau, 32, colour, size * 0.18f, true);
        for (int i = 0; i < 4; i++)
        {
            Vector2 d = Vector2.Right.Rotated(i * Mathf.Pi / 2);
            canvas.DrawLine(at + d * size * 0.4f, at + d * size, colour, size * 0.18f);
        }
    }

    public static void Flag(CanvasItem canvas, Vector2 at, float size, Color colour)
    {
        canvas.DrawLine(at + new Vector2(-size * 0.6f, -size), at + new Vector2(-size * 0.6f, size), colour, size * 0.2f);
        canvas.DrawColoredPolygon(new[] { at + new Vector2(-size * 0.5f, -size), at + new Vector2(size * 0.8f, -size * 0.5f), at + new Vector2(-size * 0.5f, 0) }, colour);
    }

    public static void Crown(CanvasItem canvas, Vector2 at, float size, Color colour) =>
        canvas.DrawColoredPolygon(new[]
        {
            at + new Vector2(-size, size * 0.6f), at + new Vector2(-size, -size * 0.6f), at + new Vector2(-size * 0.45f, 0),
            at + new Vector2(0, -size * 0.8f), at + new Vector2(size * 0.45f, 0), at + new Vector2(size, -size * 0.6f),
            at + new Vector2(size, size * 0.6f),
        }, colour);

    /// <summary>The big push-to-talk button with a calm pulse ring (under 1 Hz: no flashing).</summary>
    public static void TalkButton(CanvasItem canvas, Vector2 at, float radius, double time)
    {
        float t = (float)(time * 0.8 % 1.0);
        canvas.DrawArc(at, radius * (1.15f + t * 0.55f), 0, Mathf.Tau, 64, ScreenKit.Fade(Palette.SkyBlue, 1 - t), 6, true);
        canvas.DrawCircle(at, radius * 1.12f, Palette.ZoneOutline);
        canvas.DrawCircle(at, radius, Palette.SkyBlue);
        // microphone
        float s = radius * 0.4f;
        canvas.DrawLine(at + new Vector2(0, -s), at + new Vector2(0, s * 0.1f), Palette.CloudWhite, s * 0.8f);
        canvas.DrawCircle(at + new Vector2(0, -s), s * 0.4f, Palette.CloudWhite);
        canvas.DrawCircle(at + new Vector2(0, s * 0.1f), s * 0.4f, Palette.CloudWhite);
        canvas.DrawArc(at + new Vector2(0, s * 0.05f), s * 0.72f, 0, Mathf.Pi, 24, Palette.CloudWhite, s * 0.16f, true);
        canvas.DrawLine(at + new Vector2(0, s * 0.75f), at + new Vector2(0, s * 1.25f), Palette.CloudWhite, s * 0.16f);
    }
}

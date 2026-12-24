using Godot;

namespace IGL.Game.Views;

/// <summary>Drawing primitives shared by the full-screen views, so they look like one product.</summary>
public static class ScreenKit
{
    public const float Width = 1920;
    public const float Height = 1080;

    private static Font? _bold;
    private static Font? _heavy;

    public static Font Bold => _bold ??= Variation(0.5f, 0);

    public static Font Heavy => _heavy ??= Variation(1.1f, 3);

    public static Color Fade(Color colour, float alpha) => new(colour.R, colour.G, colour.B, alpha);

    /// <summary>Draws one line centred on (centreX, centreY), shrinking it until it fits maxWidth.</summary>
    public static void Text(CanvasItem canvas, string text, float centreX, float centreY, int size, Color colour,
                            float maxWidth = Width - 160, Font? font = null,
                            HorizontalAlignment align = HorizontalAlignment.Center)
    {
        font ??= Bold;
        size = FitSize(font, text, size, maxWidth);
        float width = Measure(font, text, size);
        float x = align switch
        {
            HorizontalAlignment.Left => centreX,
            HorizontalAlignment.Right => centreX - width,
            _ => centreX - width / 2,
        };
        float baseline = centreY + (font.GetAscent(size) - font.GetDescent(size)) / 2;
        canvas.DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1, size, colour);
    }

    public static float Measure(Font font, string text, int size) =>
        font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    public static int FitSize(Font font, string text, int size, float maxWidth)
    {
        float width = Measure(font, text, size);
        return width <= maxWidth ? size : (int)(size * maxWidth / width);
    }

    /// <summary>Opaque navy board with a faint grid and corner brackets; hides whatever is underneath.</summary>
    public static void Backdrop(CanvasItem canvas)
    {
        canvas.DrawRect(new Rect2(0, 0, Width, Height), Palette.Navy);
        Color grid = Fade(Palette.ZoneOutline, 0.35f);
        for (float x = 0; x <= Width; x += 120)
        {
            canvas.DrawLine(new Vector2(x, 0), new Vector2(x, Height), grid, 1);
        }

        for (float y = 60; y <= Height; y += 120)
        {
            canvas.DrawLine(new Vector2(0, y), new Vector2(Width, y), grid, 1);
        }

        Brackets(canvas, new Rect2(32, 32, Width - 64, Height - 64), Palette.ZoneOutline, 80, 6);
    }

    public static void Brackets(CanvasItem canvas, Rect2 r, Color colour, float arm = 32, float thickness = 4)
    {
        Vector2[] corners = { r.Position, new(r.End.X, r.Position.Y), r.End, new(r.Position.X, r.End.Y) };
        for (int i = 0; i < 4; i++)
        {
            Vector2 c = corners[i];
            canvas.DrawLine(c, c + (corners[(i + 1) % 4] - c).Normalized() * arm, colour, thickness);
            canvas.DrawLine(c, c + (corners[(i + 3) % 4] - c).Normalized() * arm, colour, thickness);
        }
    }

    /// <summary>A panel with two cut corners.</summary>
    public static void Panel(CanvasItem canvas, Rect2 r, Color fill, Color border, float thickness = 3, float cut = 24)
    {
        Vector2 p = r.Position, e = r.End;
        Vector2[] shape =
        {
            new(p.X + cut, p.Y), new(e.X, p.Y), new(e.X, e.Y - cut),
            new(e.X - cut, e.Y), new(p.X, e.Y), new(p.X, p.Y + cut),
        };
        canvas.DrawColoredPolygon(shape, fill);
        Vector2[] outline = { shape[0], shape[1], shape[2], shape[3], shape[4], shape[5], shape[0] };
        canvas.DrawPolyline(outline, border, thickness, true);
    }

    /// <summary>A draining bar; fraction is the share of time left.</summary>
    public static void TimeBar(CanvasItem canvas, Rect2 r, double fraction, Color colour)
    {
        canvas.DrawRect(r, Fade(Palette.ZoneOutline, 0.8f));
        float share = (float)Mathf.Clamp(fraction, 0, 1);
        canvas.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * share, r.Size.Y)), colour);
    }

    private static Font Variation(float embolden, int spacing) => new FontVariation
    {
        BaseFont = ThemeDB.FallbackFont,
        VariationEmbolden = embolden,
        SpacingGlyph = spacing,
    };
}

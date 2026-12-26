using Godot;

namespace IGL.Game.Views;

/// <summary>Type, text, surfaces and the background that every screen shares.</summary>
public static class ScreenKit
{
    public const float Width = 1920;
    public const float Height = 1080;

    // Type scale on the 1920x1080 canvas. Nothing is set below Small: it must read from 3 m.
    public const int Small = 28;
    public const int Body = 32;
    public const int Label = 40;
    public const int Title = 64;
    public const int Head = 112;
    public const int Hero = 220;

    public const float Margin = 96; // full screens
    public const float Edge = 32;   // the HUD

    private const string DisplayFile = "res://fonts/BigShoulders.ttf";
    private const string TextFile = "res://fonts/Archivo.ttf";

    private static Font? _bold;
    private static Font? _heavy;
    private static Font? _mid;
    private static StyleBoxFlat? _box;
    private static GradientTexture2D? _soft;

    /// <summary>Archivo Bold: labels and help.</summary>
    public static Font Bold => _bold ??= Variation(TextFile, 700, 100);

    /// <summary>Big Shoulders Black: numbers, names, titles.</summary>
    public static Font Heavy => _heavy ??= Variation(DisplayFile, 900, null);

    /// <summary>Archivo semi-condensed SemiBold, for tight places.</summary>
    public static Font Narrow => _mid ??= Variation(TextFile, 600, 87);

    public static Color Fade(Color colour, float alpha) => new(colour.R, colour.G, colour.B, alpha);

    /// <summary>One line with its middle at (x, y), shrunk until it fits maxWidth. x is the left, centre or right.</summary>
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
            _ => centreX - (width / 2),
        };
        // Capitals sit on this: centring by ascent leaves display type visibly low.
        float baseline = centreY + (size * (font == _heavy ? 0.36f : 0.35f));
        canvas.DrawString(font, new Vector2(x, baseline), text, HorizontalAlignment.Left, -1, size, colour);
    }

    /// <summary>Text that stands directly on the living scene: a soft ink rim and drop keep it legible over cloud.</summary>
    public static void Over(CanvasItem canvas, string text, float x, float y, int size, Color colour,
                            float maxWidth = Width - 160, Font? font = null,
                            HorizontalAlignment align = HorizontalAlignment.Left)
    {
        font ??= Bold;
        size = FitSize(font, text, size, maxWidth);
        float width = Measure(font, text, size);
        float left = align switch
        {
            HorizontalAlignment.Left => x,
            HorizontalAlignment.Right => x - width,
            _ => x - (width / 2),
        };
        var at = new Vector2(left, y + (size * (font == _heavy ? 0.36f : 0.35f)));
        float a = colour.A;
        if (size >= 100)
        {
            // Huge type carries itself: one soft drop, never a sticker rim.
            canvas.DrawString(font, at + new Vector2(0, size * 0.03f), text, HorizontalAlignment.Left, -1, size, Fade(Palette.Navy, 0.4f * a));
        }
        else
        {
            canvas.DrawStringOutline(font, at + new Vector2(0, 2), text, HorizontalAlignment.Left, -1, size,
                Mathf.Max(6, size / 7), Fade(Palette.Navy, 0.3f * a));
            canvas.DrawStringOutline(font, at, text, HorizontalAlignment.Left, -1, size, 3, Fade(Palette.Navy, 0.55f * a));
        }

        canvas.DrawString(font, at, text, HorizontalAlignment.Left, -1, size, colour);
    }

    // One string per character, made once: figures are drawn every frame while they count.
    private static readonly string[] Ascii = new string[128];

    /// <summary>
    /// A running number: every digit of the display face gets the same cell (the font has no tabular
    /// figures of its own), so it does not jump sideways while it counts.
    /// </summary>
    public static void Figures(CanvasItem canvas, string text, float x, float y, int size, Color colour,
                               HorizontalAlignment align = HorizontalAlignment.Left)
    {
        float width = FiguresWidth(text, size);
        float left = align switch
        {
            HorizontalAlignment.Left => x,
            HorizontalAlignment.Right => x - width,
            _ => x - (width / 2),
        };
        float cell = Measure(Heavy, "0", size) * 0.94f;
        foreach (char ch in text)
        {
            string one = Glyph(ch);
            float own = Measure(Heavy, one, size);
            float step = char.IsAsciiDigit(ch) ? cell : own;
            Over(canvas, one, left + ((step - own) / 2), y, size, colour, font: Heavy);
            left += step;
        }
    }

    public static float FiguresWidth(string text, int size)
    {
        float cell = Measure(Heavy, "0", size) * 0.94f;
        float width = 0;
        foreach (char ch in text)
        {
            width += char.IsAsciiDigit(ch) ? cell : Measure(Heavy, Glyph(ch), size);
        }

        return width;
    }

    private static string Glyph(char ch) => ch < 128 ? Ascii[ch] ??= ch.ToString() : ch.ToString();

    public static float Measure(Font font, string text, int size) =>
        font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    public static int FitSize(Font font, string text, int size, float maxWidth)
    {
        float width = Measure(font, text, size);
        return width <= maxWidth ? size : (int)(size * maxWidth / width);
    }

    /// <summary>One line, or two when one would have to be set below Small: at " · " or the space nearest the middle.</summary>
    public static string[] Lines(Font font, string text, int size, float maxWidth)
    {
        if (FitSize(font, text, size, maxWidth) >= Small)
        {
            return new[] { text };
        }

        int dot = text.IndexOf(" \u00B7 ", System.StringComparison.Ordinal);
        if (dot >= 0)
        {
            return new[] { text[..dot], text[(dot + 3)..] };
        }

        int middle = text.Length / 2;
        int before = text.LastIndexOf(' ', middle);
        int after = text.IndexOf(' ', middle);
        int cut = before < 0 || (after >= 0 && after - middle < middle - before) ? after : before;
        return cut < 0 ? new[] { text } : new[] { text[..cut], text[(cut + 1)..] };
    }

    private const string Blur = """
        shader_type canvas_item;
        uniform sampler2D screen : hint_screen_texture, filter_linear_mipmap;
        uniform float lod = 2.2;
        void fragment() {
            COLOR = vec4(textureLod(screen, SCREEN_UV, lod).rgb, 1.0);
        }
        """;

    /// <summary>
    /// THE ONE BACKGROUND HOOK of the full screens. The 3D Sky Table is the background; this only
    /// darkens the side the words are read from.
    /// </summary>
    public static void Backdrop(CanvasItem canvas, float veil = 0.55f) =>
        canvas.DrawPolygon(
            new[] { Vector2.Zero, new Vector2(1250, 0), new Vector2(1250, Height), new Vector2(0, Height) },
            new[] { Fade(Palette.Navy, veil), Fade(Palette.Navy, 0), Fade(Palette.Navy, 0), Fade(Palette.Navy, veil) });

    /// <summary>Throws everything behind a screen out of focus (the table behind result and board).</summary>
    public static void Defocus(Control screen)
    {
        // VERIFY IN GODOT: hint_screen_texture with mipmaps reads the 3D table under this canvas item.
        var glass = new ColorRect
        {
            Size = new Vector2(Width, Height), ShowBehindParent = true, MouseFilter = Control.MouseFilterEnum.Ignore,
            Material = new ShaderMaterial { Shader = new Shader { Code = Blur } },
        };
        screen.AddChild(glass);
    }

    /// <summary>A vertical gradient strip across the canvas.</summary>
    public static void Bands(CanvasItem canvas, float top, float bottom, Color from, Color to) =>
        canvas.DrawPolygon(
            new[] { new Vector2(0, top), new Vector2(Width, top), new Vector2(Width, bottom), new Vector2(0, bottom) },
            new[] { from, from, to, to });

    /// <summary>A soft round patch: cloud, contact shadow or light.</summary>
    public static void Glow(CanvasItem canvas, Vector2 centre, Vector2 size, Color colour)
    {
        if (_soft is null)
        {
            var ramp = new Gradient
            {
                Offsets = new[] { 0f, 0.45f, 0.75f, 1f },
                Colors = new[] { Colors.White, new Color(1, 1, 1, 0.6f), new Color(1, 1, 1, 0.18f), new Color(1, 1, 1, 0) },
            };
            _soft = new GradientTexture2D
            {
                Gradient = ramp, Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f),
            };
        }

        canvas.DrawTextureRect(_soft, new Rect2(centre - (size / 2), size), false, colour);
    }

    /// <summary>The one surface: solid ink, soft real shadow, 1 px warm top edge.</summary>
    public static void Surface(CanvasItem canvas, Rect2 r, float alpha = 0.92f, float radius = 18, Color? fill = null)
    {
        _box ??= new StyleBoxFlat { AntiAliasing = true };
        _box.BgColor = Fade(fill ?? Palette.Navy, alpha);
        _box.SetCornerRadiusAll((int)radius);
        _box.ShadowSize = 12;
        _box.ShadowOffset = new Vector2(0, 8);
        _box.ShadowColor = new Color(0, 0, 0, 0.26f * alpha);
        canvas.DrawStyleBox(_box, r);
        canvas.DrawLine(new Vector2(r.Position.X + radius, r.Position.Y + 1), new Vector2(r.End.X - radius, r.Position.Y + 1),
            Fade(Palette.Warm, 0.35f * alpha), 1.5f);
    }

    /// <summary>A surface with an accent stripe on its left edge, for warnings and questions.</summary>
    public static void Panel(CanvasItem canvas, Rect2 r, Color fill, Color border, float thickness = 3, float cut = 24)
    {
        Surface(canvas, r, Mathf.Max(fill.A, 0.9f), Mathf.Min(cut, 20), Fade(fill, 1));
        canvas.DrawRect(new Rect2(r.Position.X, r.Position.Y + 16, thickness + 3, r.Size.Y - 32), border);
    }

    /// <summary>A thin draining line; fraction is the share of time left.</summary>
    public static void TimeBar(CanvasItem canvas, Rect2 r, double fraction, Color colour)
    {
        canvas.DrawRect(r, Fade(Palette.CloudWhite, 0.16f));
        float share = (float)Mathf.Clamp(fraction, 0, 1);
        canvas.DrawRect(new Rect2(r.Position, new Vector2(r.Size.X * share, r.Size.Y)), colour);
    }

    private static Font Variation(string file, int weight, int? widthAxis)
    {
        var server = TextServerManager.GetPrimaryInterface();
        var axes = new Godot.Collections.Dictionary { [server.NameToTag("wght")] = weight };
        if (widthAxis is { } w)
        {
            axes[server.NameToTag("wdth")] = w;
        }

        return new FontVariation
        {
            BaseFont = GD.Load<FontFile>(file),
            VariationOpentype = axes,
            // Tabular figures, so running numbers do not shuffle sideways.
            OpentypeFeatures = new Godot.Collections.Dictionary { [server.NameToTag("tnum")] = 1 },
        };
    }
}

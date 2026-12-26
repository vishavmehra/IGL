using Godot;
using IGL.Core.Session;

namespace IGL.Game.Views;

/// <summary>Font, text helpers and marker shapes shared by the four match views.</summary>
internal static class MapDraw
{
    public static readonly Color Dim = Color.Color8(0x9A, 0xA8, 0xCC);
    public static readonly Color Panel = Color.Color8(0x0B, 0x15, 0x30, 0xE6);

    // Isosceles, point down: attackers come from the top of the map.
    private static readonly Vector2[] Enemy = { new(-20, -17), new(20, -17), new(0, 21) };
    private static readonly Vector2[] EnemyRim = { new(-20, -17), new(20, -17), new(0, 21), new(-20, -17) };
    private static readonly Vector2[] Chevron = { new(-8, 4), new(0, -5), new(8, 4) };

    private static Font? _bold;
    private static Font? _display;

    /// <summary>Phases in which bots, silhouettes and the HUD are on screen; other screens own the rest.</summary>
    public static bool InMatch(Phase phase) =>
        phase is Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve;

    /// <summary>The table with its names, squad and enemies: the match, and the practice that looks like it.</summary>
    public static bool OnTable(Phase phase) => phase == Phase.Briefing || InMatch(phase);

    /// <summary>Archivo when it is installed in res://fonts, else the engine font emboldened.</summary>
    public static Font Bold => _bold ??= Load("res://fonts/Archivo.ttf", 700, 0.8f);

    /// <summary>Big Shoulders Display for names and numbers, with the same fallback.</summary>
    public static Font Display => _display ??= Load("res://fonts/BigShoulders.ttf", 800, 0.9f);

    public static float Width(string text, int size) =>
        Bold.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    public static float TitleWidth(string text, int size) =>
        Display.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>Text with its baseline starting at <paramref name="at"/>, rimmed to survive any backdrop.</summary>
    public static void Text(CanvasItem item, Vector2 at, string text, int size, Color colour)
    {
        item.DrawStringOutline(Bold, at, text, HorizontalAlignment.Left, -1, size, 8, new Color(Palette.Navy, colour.A));
        item.DrawString(Bold, at, text, HorizontalAlignment.Left, -1, size, colour);
    }

    public static void Centred(CanvasItem item, Vector2 centre, string text, int size, Color colour) =>
        Text(item, new Vector2(centre.X - (Width(text, size) / 2f), centre.Y + (size * 0.36f)), text, size, colour);

    /// <summary>A display-face name floating over the table: a soft drop shadow under a thin ink rim.</summary>
    public static void Title(CanvasItem item, Vector2 centre, string text, int size, Color colour)
    {
        var at = new Vector2(centre.X - (TitleWidth(text, size) / 2f), centre.Y + (size * 0.36f));
        var ink = new Color(0.039f, 0.063f, 0.133f);
        item.DrawStringOutline(Display, at + new Vector2(0, 5), text, HorizontalAlignment.Left, -1, size, 18, new Color(ink, 0.22f * colour.A));
        item.DrawStringOutline(Display, at + new Vector2(0, 3), text, HorizontalAlignment.Left, -1, size, 9, new Color(ink, 0.55f * colour.A));
        item.DrawStringOutline(Display, at, text, HorizontalAlignment.Left, -1, size, 5, new Color(ink, 0.95f * colour.A));
        item.DrawString(Display, at, text, HorizontalAlignment.Left, -1, size, colour);
    }

    /// <summary>Red angular triangle. Leaves the draw transform reset.</summary>
    public static void EnemyMarker(CanvasItem item, Vector2 at)
    {
        item.DrawSetTransform(at, 0f, Vector2.One);
        item.DrawColoredPolygon(Enemy, Palette.SignalRed);
        item.DrawPolyline(EnemyRim, Palette.CloudWhite, 2.5f, true);
        item.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>Round blue circle with a chevron showing facing; 0 rotation faces up.</summary>
    public static void FriendlyMarker(CanvasItem item, Vector2 at, float facing)
    {
        item.DrawCircle(at, 18f, Palette.SkyBlue);
        item.DrawArc(at, 18f, 0f, Mathf.Tau, 32, Palette.CloudWhite, 2.5f, true);
        item.DrawSetTransform(at, facing, Vector2.One);
        item.DrawPolyline(Chevron, Palette.CloudWhite, 5f, true);
        item.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private static Font Load(string path, int weight, float embolden)
    {
        if (!ResourceLoader.Exists(path))
        {
            return new FontVariation { BaseFont = ThemeDB.FallbackFont, VariationEmbolden = embolden };
        }

        var font = new FontVariation { BaseFont = GD.Load<Font>(path) };
        font.VariationOpentype = new Godot.Collections.Dictionary { { TextServerManager.GetPrimaryInterface().NameToTag("wght"), weight } };
        return font;
    }
}

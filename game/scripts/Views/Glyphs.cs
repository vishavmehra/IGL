using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Squad;

namespace IGL.Game.Views;

/// <summary>Key caps, the squad's emblem portraits and the title medal, all drawn by us.</summary>
internal static class Glyphs
{
    private static readonly HashSet<string> Keys = new(StringComparer.Ordinal)
    {
        "1-9", "Shift", "Ctrl", "Space", "Enter", "Esc", "Button", "Up/Down", "Left/Right",
        "Q", "W", "E", "R", "T", "L", "I", "M", "D", "K", "S",
    };

    /// <summary>A keyboard key with its name; returns its width. y is the middle.</summary>
    public static float Cap(CanvasItem canvas, string key, float x, float y, int size = ScreenKit.Small, float alpha = 1)
    {
        float width = Mathf.Max(size * 1.7f, ScreenKit.Measure(ScreenKit.Bold, key, size) + (size * 0.9f));
        float h = size * 1.55f;
        ScreenKit.Surface(canvas, new Rect2(x, y - (h / 2) + 3, width, h), alpha, 9, new Color("05080f"));
        ScreenKit.Surface(canvas, new Rect2(x, y - (h / 2) - 3, width, h), alpha, 9, new Color("2b3a63"));
        ScreenKit.Text(canvas, key, x + (width / 2), y - 3, size, ScreenKit.Fade(Palette.CloudWhite, alpha), width);
        return width;
    }

    /// <summary>
    /// A help line such as "Q rotate A · E hold": a leading key name in each part becomes a key cap.
    /// Returns the width; with draw false it only measures.
    /// </summary>
    public static float KeyLine(CanvasItem canvas, string line, float x, float y, int size, Color colour, bool draw = true)
    {
        float at = x;
        foreach (string part in line.Split(" \u00B7 "))
        {
            if (at > x)
            {
                at += size;
            }

            int space = part.IndexOf(' ');
            string head = space < 0 ? part : part[..space];
            string key = head.TrimEnd(':');
            string rest = part;
            if (Keys.Contains(key))
            {
                at += draw ? Cap(canvas, key, at, y, size) : Mathf.Max(size * 1.7f, ScreenKit.Measure(ScreenKit.Bold, key, size) + (size * 0.9f));
                at += size * 0.4f;
                rest = space < 0 ? "" : part[(space + 1)..];
            }

            if (draw && rest.Length > 0)
            {
                ScreenKit.Over(canvas, rest, at, y, size, colour);
            }

            at += ScreenKit.Measure(ScreenKit.Bold, rest, size);
        }

        return at - x;
    }

    /// <summary>
    /// A teammate's portrait: a helmeted game piece whose visor and crest differ by name,
    /// so the four are told apart by shape.
    /// </summary>
    public static void Emblem(CanvasItem canvas, BotId bot, Vector2 at, float r)
    {
        var blue = Palette.SkyBlue;
        var ink = Palette.Navy;
        var light = Palette.CloudWhite;
        canvas.DrawCircle(at, r, new Color("1d4f86"));
        canvas.DrawCircle(at + new Vector2(-r * 0.12f, -r * 0.14f), r * 0.82f, new Color("2a6cb4"));
        canvas.DrawArc(at, r - 1, Mathf.Pi * 0.75f, Mathf.Pi * 1.6f, 24, Palette.Warm, 2.5f, true);
        // Shoulders.
        Poly(canvas, at, r, Palette.Stone, -0.7f, 0.72f, -0.42f, 0.34f, 0.42f, 0.34f, 0.7f, 0.72f, 0f, 0.98f);
        switch (bot)
        {
            case BotId.Nova: // round helmet, star crest, one wide visor
                canvas.DrawCircle(at + new Vector2(0, -r * 0.05f), r * 0.47f, light);
                Poly(canvas, at, r, ink, -0.38f, -0.14f, 0.38f, -0.14f, 0.3f, 0.12f, -0.3f, 0.12f);
                Poly(canvas, at, r, Palette.Gold, 0f, -0.88f, 0.09f, -0.6f, 0.34f, -0.56f, 0.09f, -0.48f, 0f, -0.3f, -0.09f, -0.48f, -0.34f, -0.56f, -0.09f, -0.6f);
                break;
            case BotId.Rook: // square battlement helmet, two eyes
                Poly(canvas, at, r, light, -0.46f, 0.36f, -0.46f, -0.66f, -0.25f, -0.66f, -0.25f, -0.46f, -0.1f, -0.46f, -0.1f, -0.66f, 0.1f, -0.66f, 0.1f, -0.46f, 0.25f, -0.46f, 0.25f, -0.66f, 0.46f, -0.66f, 0.46f, 0.36f);
                Poly(canvas, at, r, ink, -0.34f, -0.24f, -0.08f, -0.24f, -0.08f, -0.02f, -0.34f, -0.02f);
                Poly(canvas, at, r, ink, 0.08f, -0.24f, 0.34f, -0.24f, 0.34f, -0.02f, 0.08f, -0.02f);
                break;
            case BotId.Echo: // headset dome with side cups and arcs
                canvas.DrawCircle(at + new Vector2(0, -r * 0.05f), r * 0.42f, light);
                canvas.DrawArc(at + new Vector2(0, -r * 0.08f), r * 0.6f, Mathf.Pi * 1.05f, Mathf.Pi * 1.95f, 24, Palette.Stone, r * 0.12f, true);
                canvas.DrawCircle(at + new Vector2(-r * 0.53f, 0), r * 0.17f, Palette.Stone);
                canvas.DrawCircle(at + new Vector2(r * 0.53f, 0), r * 0.17f, Palette.Stone);
                canvas.DrawCircle(at + new Vector2(0, -r * 0.08f), r * 0.17f, ink);
                canvas.DrawArc(at + new Vector2(0, -r * 0.08f), r * 0.29f, -0.6f, 0.6f, 10, ink, r * 0.07f, true);
                break;
            default: // Vale: pointed hood, V visor
                Poly(canvas, at, r, light, 0f, -0.82f, 0.5f, -0.2f, 0.4f, 0.36f, -0.4f, 0.36f, -0.5f, -0.2f);
                canvas.DrawPolyline(new[] { at + new Vector2(-r * 0.3f, -r * 0.18f), at + new Vector2(0, r * 0.12f), at + new Vector2(r * 0.3f, -r * 0.18f) }, ink, r * 0.15f, true);
                break;
        }
    }

    /// <summary>The title as a medal: two ribbon tails, a toothed gold disc and one mark per round won.</summary>
    public static void Medal(CanvasItem canvas, Vector2 at, float r, int stars)
    {
        ScreenKit.Glow(canvas, at, new Vector2(r * 4, r * 4), ScreenKit.Fade(Palette.Gold, 0.3f));
        Poly(canvas, at, r, new Color("2a6cb4"), -0.75f, 0.3f, -0.15f, 0.6f, -0.5f, 1.8f, -0.72f, 1.45f, -1.1f, 1.55f);
        Poly(canvas, at, r, new Color("1d4f86"), 0.75f, 0.3f, 0.15f, 0.6f, 0.5f, 1.8f, 0.72f, 1.45f, 1.1f, 1.55f);
        var teeth = new Vector2[48];
        for (int i = 0; i < teeth.Length; i++)
        {
            teeth[i] = at + (Vector2.Up.Rotated(i * Mathf.Tau / teeth.Length) * r * (i % 2 == 0 ? 1.08f : 0.98f));
        }

        canvas.DrawColoredPolygon(teeth, new Color("c98e1f"));
        canvas.DrawCircle(at + new Vector2(-r * 0.04f, -r * 0.05f), r * 0.9f, Palette.Gold);
        canvas.DrawCircle(at, r * 0.68f, new Color("e2a62d"));
        canvas.DrawArc(at, r * 0.79f, Mathf.Pi * 0.8f, Mathf.Pi * 1.6f, 32, Palette.Warm, r * 0.05f, true);
        int n = Math.Clamp(stars, 1, 3);
        for (int i = 0; i < n; i++)
        {
            var p = at + new Vector2((i - ((n - 1) / 2f)) * r * 0.42f, n == 3 && i == 1 ? -r * 0.12f : 0);
            Star(canvas, p, r * (n == 1 ? 0.42f : 0.22f), stars > 0 ? Palette.Navy : ScreenKit.Fade(Palette.Navy, 0.35f));
        }
    }

    public static void Star(CanvasItem canvas, Vector2 at, float r, Color colour)
    {
        var points = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            points[i] = at + (Vector2.Up.Rotated(i * Mathf.Pi / 5) * (i % 2 == 0 ? r : r * 0.44f));
        }

        canvas.DrawColoredPolygon(points, colour);
    }

    // Points are (x, y) pairs in units of r around the centre.
    private static void Poly(CanvasItem canvas, Vector2 at, float r, Color colour, params float[] xy)
    {
        var points = new Vector2[xy.Length / 2];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = at + (new Vector2(xy[i * 2], xy[(i * 2) + 1]) * r);
        }

        canvas.DrawColoredPolygon(points, colour);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Leaderboard;

namespace IGL.Game.Views;

/// <summary>The top-N table, shared by the in-flow screen and the second-monitor window.</summary>
public static class BoardPainter
{
    /// <summary>The board's title, one word to a line, the last one in gold.</summary>
    public static void Heading(CanvasItem canvas, float x, float y, float width = 600)
    {
        string[] words = Strings.Get(Strings.UiBoardTitle).Split(' ');
        // One size for all the words, set by the widest.
        int size = 190;
        foreach (string word in words)
        {
            size = Math.Min(size, ScreenKit.FitSize(ScreenKit.Heavy, word, 190, width));
        }

        for (int i = 0; i < words.Length; i++)
        {
            ScreenKit.Over(canvas, words[i], x, y + (i * 182), size, i == words.Length - 1 ? Palette.Gold : Palette.CloudWhite, width, ScreenKit.Heavy);
        }
    }

    /// <summary>Rows fill the given area; highlightRank is 1-based, 0 for none.</summary>
    public static void Table(CanvasItem canvas, IReadOnlyList<LeaderboardEntry> entries, int rows,
                             Rect2 area, int highlightRank, float pop = 1)
    {
        float rowHeight = area.Size.Y / rows;
        float w = area.Size.X;
        float x = area.Position.X;
        int size = (int)Math.Min(rowHeight * 0.76f, w * 0.085f);
        int titleSize = Math.Max(ScreenKit.Small, (int)(size * 0.4f));
        ScreenKit.Surface(canvas, area.Grow(20), 0.86f, 28);
        for (int i = 0; i < rows; i++)
        {
            float y = area.Position.Y + (i * rowHeight);
            float mid = y + (rowHeight / 2);
            bool mine = i + 1 == highlightRank;
            var ink = Palette.CloudWhite;
            var gold = Palette.Gold;
            if (mine)
            {
                // Your row is a solid gold bar that grows into place, so the eye finds it.
                // Wider than the table, never taller: it must not cover its neighbours.
                var bar = new Rect2(x - (40 * pop), y + 2, w + (80 * pop), rowHeight - 4);
                ScreenKit.Surface(canvas, bar, 1, 16, Palette.Gold);
                ink = gold = Palette.Navy;
            }
            else if (i > 0 && i != highlightRank)
            {
                canvas.DrawRect(new Rect2(x + 20, y, w - 40, 1), ScreenKit.Fade(Palette.CloudWhite, 0.1f));
            }

            var rankColour = mine ? Palette.Navy : i < 3 ? Palette.Gold : Palette.Dim;
            ScreenKit.Text(canvas, (i + 1).ToString(CultureInfo.InvariantCulture), x + (w * 0.075f), mid, (int)(size * 0.8f), rankColour, w * 0.09f, ScreenKit.Heavy, HorizontalAlignment.Right);
            if (i >= entries.Count)
            {
                canvas.DrawRect(new Rect2(x + (w * 0.13f), mid - 2, w * 0.1f, 4), ScreenKit.Fade(Palette.CloudWhite, 0.2f));
                continue;
            }

            LeaderboardEntry e = entries[i];
            ScreenKit.Text(canvas, e.Initials, x + (w * 0.13f), mid, size, ink, w * 0.26f, ScreenKit.Heavy, HorizontalAlignment.Left);
            Title(canvas, e.Title, x + (w * 0.41f), mid, titleSize, mine ? Palette.Navy : Palette.Dim, w * 0.36f);
            ScreenKit.Text(canvas, Math.Max(0, e.Score).ToString("N0", CultureInfo.InvariantCulture), x + (w * 0.965f), mid, size, gold, w * 0.2f, ScreenKit.Heavy, HorizontalAlignment.Right);
        }
    }

    // In the narrow keyboard column a long title goes narrower, then onto two lines, never smaller.
    private static void Title(CanvasItem canvas, string title, float x, float mid, int size, Color colour, float room)
    {
        var font = ScreenKit.Measure(ScreenKit.Bold, title, size) <= room ? ScreenKit.Bold : ScreenKit.Narrow;
        string[] lines = ScreenKit.Measure(font, title, size) <= room ? new[] { title } : title.Split(' ', 2);
        for (int i = 0; i < lines.Length; i++)
        {
            float y = mid + ((i - ((lines.Length - 1) / 2f)) * size * 1.1f);
            ScreenKit.Text(canvas, lines[i], x, y, size, colour, room, font, HorizontalAlignment.Left);
        }
    }

    /// <summary>The all-time best, crown first, its name above it, starting at x.</summary>
    public static void AllTime(CanvasItem canvas, AllTimeBest? best, float x, float y)
    {
        if (best is null)
        {
            return;
        }

        string text = best.Initials + "  " + Math.Max(0, best.Score).ToString("N0", CultureInfo.InvariantCulture);
        Icons.Crown(canvas, new Vector2(x + 30, y), 28, Palette.Gold);
        // 420 wide: the split second-monitor table starts 600 from the left edge.
        ScreenKit.Over(canvas, Strings.Get(Strings.UiBoardAllTime), x + 82, y - 48, ScreenKit.Small, Palette.Dim, 420);
        ScreenKit.Over(canvas, text, x + 82, y, 56, Palette.Gold, 420, ScreenKit.Heavy);
    }
}

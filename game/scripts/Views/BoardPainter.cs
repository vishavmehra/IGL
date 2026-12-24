using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using IGL.Core.Leaderboard;

namespace IGL.Game.Views;

/// <summary>The top-N table, shared by the in-flow screen and the second-monitor window.</summary>
public static class BoardPainter
{
    /// <summary>Rows fill the given width; highlightRank is 1-based, 0 for none.</summary>
    public static void Table(CanvasItem canvas, IReadOnlyList<LeaderboardEntry> entries, int rows,
                             Rect2 area, int highlightRank, float pop = 1)
    {
        float rowHeight = area.Size.Y / rows;
        float w = area.Size.X;
        float x = area.Position.X;
        int size = (int)(rowHeight * 0.62f);
        for (int i = 0; i < rows; i++)
        {
            float y = area.Position.Y + i * rowHeight;
            float mid = y + rowHeight / 2 - 3;
            bool mine = i + 1 == highlightRank;
            var rect = new Rect2(x, y, w, rowHeight - 6);
            if (mine)
            {
                // The newest score grows into place, so the eye finds it.
                rect = rect.Grow(14 * (1 - pop));
                canvas.DrawRect(rect, ScreenKit.Fade(Palette.Gold, 0.28f));
                canvas.DrawRect(rect, Palette.Gold, false, 4);
            }
            else
            {
                canvas.DrawRect(rect, ScreenKit.Fade(Palette.ZoneOutline, i % 2 == 0 ? 0.7f : 0.4f));
            }

            Color rankColour = i < 3 ? Palette.Gold : ScreenKit.Fade(Palette.CloudWhite, 0.7f);
            ScreenKit.Text(canvas, (i + 1).ToString(CultureInfo.InvariantCulture), x + w * 0.06f, mid, size, rankColour, w * 0.09f);
            if (i >= entries.Count)
            {
                canvas.DrawLine(new Vector2(x + w * 0.14f, mid), new Vector2(x + w * 0.28f, mid), ScreenKit.Fade(Palette.CloudWhite, 0.3f), 4);
                continue;
            }

            LeaderboardEntry e = entries[i];
            ScreenKit.Text(canvas, e.Initials, x + w * 0.13f, mid, size, Palette.CloudWhite, w * 0.24f, ScreenKit.Heavy, HorizontalAlignment.Left);
            ScreenKit.Text(canvas, e.Title, x + w * 0.40f, mid, (int)(size * 0.7f), ScreenKit.Fade(Palette.CloudWhite, 0.75f), w * 0.36f, align: HorizontalAlignment.Left);
            ScreenKit.Text(canvas, Math.Max(0, e.Score).ToString("N0", CultureInfo.InvariantCulture), x + w * 0.97f, mid, size, Palette.Gold, w * 0.2f, align: HorizontalAlignment.Right);
        }
    }

    public static void AllTime(CanvasItem canvas, AllTimeBest? best, float centreX, float y)
    {
        if (best is null)
        {
            return;
        }

        string text = best.Initials + "  " + Math.Max(0, best.Score).ToString("N0", CultureInfo.InvariantCulture);
        float half = ScreenKit.Measure(ScreenKit.Bold, text, 44) / 2;
        Icons.Crown(canvas, new Vector2(centreX - half - 50, y), 28, Palette.Gold);
        ScreenKit.Text(canvas, text, centreX, y, 44, Palette.Gold, 700);
    }
}

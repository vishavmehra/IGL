using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Score, title, round pips, point breakdown and the best call.</summary>
public sealed partial class ResultView : ScreenView
{
    private const double CountUpSeconds = 1.2;

    // Which rounds were won, in order; the summary only carries how many.
    private readonly Dictionary<int, bool> _rounds = new();

    public override void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case RoundEnded ended:
                _rounds[ended.RoundIndex] = ended.Won;
                break;
            case ResetCompleted:
                _rounds.Clear();
                break;
        }
    }

    protected override bool Owns(Phase phase) => phase == Phase.Result;

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        if (view.Result is not { } result)
        {
            return;
        }

        float t = (float)Math.Clamp(Shown / CountUpSeconds, 0, 1);
        int shownScore = (int)Math.Round(Math.Max(0, result.Total) * (1 - MathF.Pow(1 - t, 3)));

        ScreenKit.Text(this, Strings.Get(Strings.UiResultScore), 960, 95, 44, Palette.CloudWhite);
        ScreenKit.Text(this, Number(shownScore), 960, 240, 230, Palette.Gold, font: ScreenKit.Heavy);
        ScreenKit.Panel(this, new Rect2(510, 370, 900, 130), ScreenKit.Fade(Palette.Gold, 0.16f), Palette.Gold, 5, 36);
        ScreenKit.Text(this, result.Title, 960, 435, 90, Palette.CloudWhite, 840, ScreenKit.Heavy);

        PaintPips(host.Config.RoundCount);
        PaintBreakdown(view);
        PaintStats(result);
        PaintBestCall(result);

        double total = host.Config.ResultSeconds;
        ScreenKit.TimeBar(this, new Rect2(410, 1010, 1100, 12), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private static string Number(int value) => Math.Max(0, value).ToString("N0", CultureInfo.InvariantCulture);

    // One pip per round, numbered: a tick if it was won, a cross if it was lost.
    private void PaintPips(int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            var at = new Vector2(960 + (i - (rounds - 1) / 2f) * 130, 562);
            bool isWon = _rounds.GetValueOrDefault(i);
            Color edge = isWon ? Palette.Mint : Palette.SignalRed;
            DrawCircle(at, 44, ScreenKit.Fade(edge, 0.2f));
            DrawArc(at, 44, 0, Mathf.Tau, 48, edge, 6, true);
            if (isWon)
            {
                Icons.Check(this, at, 24, Palette.Mint);
            }
            else
            {
                DrawLine(at + new Vector2(-16, -16), at + new Vector2(16, 16), edge, 9, true);
                DrawLine(at + new Vector2(-16, 16), at + new Vector2(16, -16), edge, 9, true);
            }

            ScreenKit.Text(this, (i + 1).ToString(CultureInfo.InvariantCulture), at.X, 630, 32, Palette.CloudWhite);
        }
    }

    // Icons instead of labels: crosshair = calls, arrow = orders, flag = rounds.
    private void PaintBreakdown(SessionView view)
    {
        int[] points = { view.Score.CallPoints, view.Score.OrderPoints, view.Score.RoundPoints };
        for (int i = 0; i < 3; i++)
        {
            float x = 140;
            float y = 570 + i * 110;
            ScreenKit.Panel(this, new Rect2(x, y, 360, 90), ScreenKit.Fade(Palette.ZoneOutline, 0.7f), Palette.ZoneOutline);
            var icon = new Vector2(x + 62, y + 45);
            switch (i)
            {
                case 0:
                    Icons.Crosshair(this, icon, 30, Palette.SkyBlue);
                    break;
                case 1:
                    Icons.Arrow(this, icon - new Vector2(30, 0), icon + new Vector2(34, 0), 14, Palette.SkyBlue);
                    break;
                default:
                    Icons.Flag(this, icon, 30, Palette.SkyBlue);
                    break;
            }

            ScreenKit.Text(this, Number(points[i]), x + 325, y + 45, 56, Palette.CloudWhite, 210, align: HorizontalAlignment.Right);
        }
    }

    private void PaintStats(ResultSummary result)
    {
        float y = 695;
        if (result.FastestMs is { } ms)
        {
            Stat(Strings.Format(Strings.UiResultFastest, ("ms", ms.ToString(CultureInfo.InvariantCulture))), y, 52);
            y += 80;
        }

        Stat(Strings.Format(Strings.UiResultAccuracy, ("pct", result.AccuracyPct.ToString(CultureInfo.InvariantCulture))), y, 52);
        if (result.FasterThanPct is { } pct)
        {
            ScreenKit.Text(this, Strings.Format(Strings.UiResultPercentile, ("pct", pct.ToString(CultureInfo.InvariantCulture))),
                960, y + 80, 40, Palette.Mint, 780);
        }
    }

    private void Stat(string text, float y, int size) => ScreenKit.Text(this, text, 960, y, size, Palette.CloudWhite, 780);

    private void PaintBestCall(ResultSummary result)
    {
        if (result.BestCall is not { } best)
        {
            return;
        }

        ScreenKit.Panel(this, new Rect2(1420, 570, 360, 310), ScreenKit.Fade(Palette.ZoneOutline, 0.7f), Palette.Mint, 4);
        ScreenKit.Text(this, Strings.Get(Strings.UiReplayTitle), 1600, 615, 32, Palette.CloudWhite, 320);
        Icons.Check(this, new Vector2(1600, 690), 32, Palette.Mint);
        ScreenKit.Text(this, CallText.Phrase(best), 1600, 770, 60, Palette.CloudWhite, 320, ScreenKit.Heavy);
        ScreenKit.Text(this, "+" + Number(best.Points), 1600, 840, 48, Palette.Gold, 320);
    }
}

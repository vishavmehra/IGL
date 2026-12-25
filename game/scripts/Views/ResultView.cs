using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Audio;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Score, title, round pips, point breakdown and the best call.</summary>
public sealed partial class ResultView : ScreenView
{
    private const double CountUpSeconds = 1.2;
    private const int MinPercentile = 20;
    private const double CaptionSeconds = 1.8; // content.md 8
    private const float Column = ScreenKit.Margin + 8;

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

    private string? _line;
    private double _lineUntil;

    public override void _EnterTree() => VoiceLinePlayer.Started += OnLine;

    public override void _ExitTree() => VoiceLinePlayer.Started -= OnLine;

    private void OnLine(string lineId)
    {
        if (Visible && Caption.IsTeammate(lineId))
        {
            _line = lineId;
            _lineUntil = Shown + CaptionSeconds;
        }
    }

    protected override void Entered() => _line = null;

    protected override bool Owns(Phase phase) => phase == Phase.Result;

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        if (view.Result is not { } result)
        {
            return;
        }

        const float x = ScreenKit.Margin;
        ScreenKit.Over(this, Strings.Get(Strings.UiResultScore), x + 6, 108, ScreenKit.Label, Palette.Dim);

        // The one big moment: the number counts up, lands with a small overshoot and throws its light.
        float land = Motion.At(Shown, CountUpSeconds, 0.35);
        float punch = Motion.Reduced || land <= 0 ? 1 : 1 + (0.06f * Mathf.Sin(land * Mathf.Pi));
        string score = Number(Motion.Roll(Math.Max(0, result.Total), Shown, CountUpSeconds));
        int size = (int)Math.Min(440, 440 * 940 / ScreenKit.FiguresWidth(Number(result.Total), 440));
        ScreenKit.Glow(this, new Vector2(x + 340, 340), new Vector2(1200, 620) * punch,
            ScreenKit.Fade(Palette.Gold, 0.10f + (0.14f * Motion.Out(land))));
        ScreenKit.Figures(this, score, x, 340, (int)(size * punch), Palette.Gold);

        PaintRounds(host.Config.RoundCount);
        PaintWhy(view);
        PaintTitle(result);
        PaintBest(result);
        if (_line is not null && Shown < _lineUntil)
        {
            Caption.Draw(this, _line, 1480 - (Caption.Width(_line) / 2), 1010, 760);
        }

        double total = host.Config.ResultSeconds;
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private static string Number(int value) => Math.Max(0, value).ToString("N0", CultureInfo.InvariantCulture);

    // One mark per round, numbered: a tick if it was won, a cross if it was lost.
    private void PaintRounds(int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            float t = Motion.At(Shown, CountUpSeconds + 0.2 + (i * 0.15), 0.3);
            var at = new Vector2(Column + 44 + (i * 112), 610 + Motion.Rise(t, 20));
            bool won = _rounds.GetValueOrDefault(i);
            var colour = ScreenKit.Fade(won ? Palette.Mint : Palette.SignalRed, Motion.Out(t));
            DrawCircle(at, 44, ScreenKit.Fade(Palette.Navy, 0.85f));
            if (won)
            {
                DrawArc(at, 44, 0, Mathf.Tau, 48, colour, 6, true);
                Icons.Check(this, at, 22, colour);
            }
            else
            {
                DrawLine(at + new Vector2(-16, -16), at + new Vector2(16, 16), colour, 9, true);
                DrawLine(at + new Vector2(-16, 16), at + new Vector2(16, -16), colour, 9, true);
            }

            ScreenKit.Over(this, (i + 1).ToString(CultureInfo.InvariantCulture), at.X, 690, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Center);
        }
    }

    // Why you got it, in three figures. Icons instead of labels: crosshair = calls, arrow = orders, flag = rounds.
    private void PaintWhy(SessionView view)
    {
        int[] points = { view.Score.CallPoints, view.Score.OrderPoints, view.Score.RoundPoints };
        DrawRect(new Rect2(Column, 740, 820, 2), ScreenKit.Fade(Palette.CloudWhite, 0.18f));
        for (int i = 0; i < 3; i++)
        {
            float at = Column + (i * 290);
            var icon = new Vector2(at + 28, 806);
            switch (i)
            {
                case 0:
                    Icons.Crosshair(this, icon, 28, Palette.SkyBlue);
                    break;
                case 1:
                    Icons.Arrow(this, icon - new Vector2(28, 0), icon + new Vector2(30, 0), 13, Palette.SkyBlue);
                    break;
                default:
                    Icons.Flag(this, icon, 28, Palette.SkyBlue);
                    break;
            }

            string text = points[i] < 0 ? "-" + Number(-points[i]) : Number(points[i]);
            ScreenKit.Over(this, text, at + 76, 806, 80, Palette.CloudWhite, 190, ScreenKit.Heavy);
        }

        DrawRect(new Rect2(Column, 870, 820, 2), ScreenKit.Fade(Palette.CloudWhite, 0.18f));
    }

    private void PaintTitle(ResultSummary result)
    {
        float t = Motion.At(Shown, CountUpSeconds + 0.1, 0.45);
        if (t <= 0)
        {
            return;
        }

        var at = new Vector2(1480, 260 + Motion.Rise(t, -90));
        ScreenKit.Glow(this, new Vector2(1480, 420), new Vector2(940, 760), ScreenKit.Fade(Palette.Navy, 0.75f));
        Glyphs.Medal(this, at, 130 * (Motion.Reduced ? 1 : Motion.Land(t)), result.RoundsWon);
        ScreenKit.Over(this, result.Title, 1480, 570, 144, ScreenKit.Fade(Palette.CloudWhite, Motion.Out(t)), 780, ScreenKit.Heavy, HorizontalAlignment.Center);
    }

    // One best stat, large, with the field comparison under it.
    private void PaintBest(ResultSummary result)
    {
        const float x = 1480;
        const float wide = 760;
        string accuracy = Strings.Format(Strings.UiResultAccuracy, ("pct", result.AccuracyPct.ToString(CultureInfo.InvariantCulture)));
        string best = result.FastestMs is { } ms
            ? Strings.Format(Strings.UiResultFastest, ("ms", ms.ToString(CultureInfo.InvariantCulture)))
            : accuracy;
        ScreenKit.Over(this, best, x, 760, 104, Palette.CloudWhite, wide, ScreenKit.Heavy, HorizontalAlignment.Center);
        float y = 860;
        if (result.FastestMs is not null)
        {
            ScreenKit.Over(this, accuracy, x, y, ScreenKit.Label, Palette.CloudWhite, wide, align: HorizontalAlignment.Center);
            y += 60;
        }

        // The slowest players are not told they beat nobody.
        if (result.FasterThanPct is { } pct && pct >= MinPercentile)
        {
            ScreenKit.Over(this, Strings.Format(Strings.UiResultPercentile, ("pct", pct.ToString(CultureInfo.InvariantCulture))),
                x, y, ScreenKit.Body, Palette.Mint, wide, align: HorizontalAlignment.Center);
        }

        if (result.BestCall is not { } call)
        {
            return;
        }

        // The player's own words close the left column.
        ScreenKit.Over(this, Strings.Get(Strings.UiReplayTitle), Column, 918, ScreenKit.Small, Palette.Dim);
        string words = CallText.Phrase(call);
        ScreenKit.Over(this, words, Column, 990, 96, Palette.CloudWhite, 540, ScreenKit.Heavy);
        float after = Column + Mathf.Min(ScreenKit.Measure(ScreenKit.Heavy, words, 96), 540) + 56;
        Icons.Check(this, new Vector2(after, 992), 26, Palette.Mint);
        ScreenKit.Over(this, "+" + Number(call.Points), after + 56, 990, 96, Palette.Gold, 200, ScreenKit.Heavy);
    }
}

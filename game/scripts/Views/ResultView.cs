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
    private const float Column = ScreenKit.Margin;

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

    public override void _Ready()
    {
        base._Ready();
        ScreenKit.Defocus(this);
    }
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
        ScreenKit.Backdrop(this, 0.65f);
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
        int size = (int)Math.Min(400, 400 * 900 / ScreenKit.FiguresWidth(Number(result.Total), 400));
        ScreenKit.Glow(this, new Vector2(x + 340, 320), new Vector2(1200, 620) * punch,
            ScreenKit.Fade(Palette.Gold, 0.08f + (0.12f * Motion.Out(land))));
        // Scaled, not resized: every new font size is another glyph atlas kept for the life of the game.
        DrawSetTransform(new Vector2(x, 320) * (1 - punch), 0, new Vector2(punch, punch));
        ScreenKit.Figures(this, score, x, 320, size, Palette.Gold);
        DrawSetTransform(Vector2.Zero);

        PaintReward(result);
        DrawRect(new Rect2(x, 860, ScreenKit.Width - (2 * x), 2), ScreenKit.Fade(Palette.CloudWhite, 0.2f));
        PaintLabels();
        PaintRounds(host.Config.RoundCount);
        PaintWhy(view);
        PaintBest(result);
        if (_line is not null && Shown < _lineUntil)
        {
            Caption.Draw(this, _line, ScreenKit.Width - x - Caption.Width(_line), 830, 760);
        }

        double total = host.Config.ResultSeconds;
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private static string Number(int value) => Math.Max(0, value).ToString("N0", CultureInfo.InvariantCulture);

    // The title is the reward, with the field comparison and the best stat under it.
    private void PaintReward(ResultSummary result)
    {
        const float x = ScreenKit.Margin;
        float t = Motion.At(Shown, CountUpSeconds + 0.1, 0.45);
        if (t <= 0)
        {
            return;
        }

        float alpha = Motion.Out(t);
        ScreenKit.Over(this, result.Title, x, 600 + Motion.Rise(t, 40), 128, ScreenKit.Fade(Palette.CloudWhite, alpha), 1100, ScreenKit.Heavy);
        float y = 724;

        // The slowest players are not told they beat nobody.
        if (result.FasterThanPct is { } pct && pct >= MinPercentile)
        {
            ScreenKit.Over(this, Strings.Format(Strings.UiResultPercentile, ("pct", pct.ToString(CultureInfo.InvariantCulture))),
                x, y, 64, ScreenKit.Fade(Palette.Mint, alpha), 1100, ScreenKit.Heavy);
            y += 70;
        }

        string accuracy = Strings.Format(Strings.UiResultAccuracy, ("pct", result.AccuracyPct.ToString(CultureInfo.InvariantCulture)));
        string stats = result.FastestMs is { } ms
            ? Strings.Format(Strings.UiResultFastest, ("ms", ms.ToString(CultureInfo.InvariantCulture))) + "  \u00B7  " + accuracy
            : accuracy;
        ScreenKit.Over(this, stats, x, y, ScreenKit.Label, ScreenKit.Fade(Palette.CloudWhite, alpha), 1100);
    }

    // The row says what each figure is: a first-time player reads it without knowing the icons.
    private void PaintLabels()
    {
        ScreenKit.Over(this, Strings.Get(Strings.UiResultRounds), Column, 904, ScreenKit.Small, Palette.Dim);
        ScreenKit.Over(this, Strings.Get(Strings.UiResultCalls), 420, 904, ScreenKit.Small, Palette.Dim, 200);
        ScreenKit.Over(this, Strings.Get(Strings.UiResultOrders), 650, 904, ScreenKit.Small, Palette.Dim, 220);
        ScreenKit.Over(this, Strings.Get(Strings.UiResultRoundWins), 880, 904, ScreenKit.Small, Palette.Dim, 250);
    }

    // One mark per round: a tick if it was won, a cross if it was lost.
    private void PaintRounds(int rounds)
    {
        for (int i = 0; i < rounds; i++)
        {
            float t = Motion.At(Shown, CountUpSeconds + 0.2 + (i * 0.15), 0.3);
            var at = new Vector2(Column + 28 + (i * 78), 956 + Motion.Rise(t, 20));
            bool won = _rounds.GetValueOrDefault(i);
            var colour = ScreenKit.Fade(won ? Palette.Mint : Palette.SignalRed, Motion.Out(t));
            DrawCircle(at, 30, ScreenKit.Fade(Palette.Navy, 0.85f));
            if (won)
            {
                DrawArc(at, 30, 0, Mathf.Tau, 48, colour, 5, true);
                Icons.Check(this, at, 15, colour);
            }
            else
            {
                DrawLine(at + new Vector2(-12, -12), at + new Vector2(12, 12), colour, 7, true);
                DrawLine(at + new Vector2(-12, 12), at + new Vector2(12, -12), colour, 7, true);
            }
        }
    }

    // Why you got it, in three figures. Icons instead of labels: crosshair = calls, arrow = orders, flag = rounds.
    private void PaintWhy(SessionView view)
    {
        int[] points = { view.Score.CallPoints, view.Score.OrderPoints, view.Score.RoundPoints };
        for (int i = 0; i < 3; i++)
        {
            float at = 420 + (i * 230);
            var icon = new Vector2(at + 22, 956);
            switch (i)
            {
                case 0:
                    Icons.Crosshair(this, icon, 22, Palette.SkyBlue);
                    break;
                case 1:
                    Icons.Arrow(this, icon - new Vector2(22, 0), icon + new Vector2(24, 0), 10, Palette.SkyBlue);
                    break;
                default:
                    Icons.Flag(this, icon, 22, Palette.SkyBlue);
                    break;
            }

            string text = points[i] < 0 ? "-" + Number(-points[i]) : Number(points[i]);
            ScreenKit.Over(this, text, at + 60, 956, 64, Palette.CloudWhite, 150, ScreenKit.Heavy);
        }
    }

    // The player's own words close the row.
    private void PaintBest(ResultSummary result)
    {
        if (result.BestCall is not { } call)
        {
            return;
        }

        const float x = 1180;
        ScreenKit.Over(this, Strings.Get(Strings.UiReplayTitle), x, 904, ScreenKit.Small, Palette.Dim);
        string words = CallText.Phrase(call);
        ScreenKit.Over(this, words, x, 978, 72, Palette.CloudWhite, 420, ScreenKit.Heavy);
        float after = x + Mathf.Min(ScreenKit.Measure(ScreenKit.Heavy, words, 72), 420) + 44;
        Icons.Check(this, new Vector2(after, 980), 20, Palette.Mint);
        ScreenKit.Over(this, "+" + Number(call.Points), after + 40, 978, 72, Palette.Gold, 180, ScreenKit.Heavy);
    }
}

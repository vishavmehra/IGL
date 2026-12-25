using System;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Idle screen for the queue, plus the "stay quiet" calibration prompt.</summary>
public sealed partial class AttractView : ScreenView
{
    private const double CaptionSeconds = 2.5;

    private string? _caption;
    private double _captionUntil;

    protected override bool Owns(Phase phase) => phase is Phase.Attract or Phase.Calibrate or Phase.Reset;

    public override void OnEvent(GameEvent e)
    {
        if (e is VoiceLineRequested { Speaker: VoiceLines.Commander } line)
        {
            _caption = Strings.Get(line.LineId);
            _captionUntil = Shown + CaptionSeconds;
        }
    }

    protected override void Entered()
    {
        _caption = null;
        _captionUntil = 0;
    }

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        if (view.Phase == Phase.Reset)
        {
            return;   // the empty sky for its second
        }

        if (view.Phase == Phase.Calibrate)
        {
            PaintCalibrate(host, view);
        }
        else
        {
            PaintAttract(host, view.KeyboardMode);
        }
    }

    private void PaintAttract(IGameHost host, bool keyboard)
    {
        const float x = ScreenKit.Margin;
        ScreenKit.Over(this, "IGL", x - 10, 340, 600, Palette.CloudWhite, font: ScreenKit.Heavy);
        DrawRect(new Rect2(x + 4, 568, 120, 10), Palette.Gold);
        ScreenKit.Over(this, Strings.Get(Strings.UiAttractTag), x + 4, 650, 104, Palette.Gold, font: ScreenKit.Heavy);

        // The one action: the button and its words, alone at the bottom left.
        string prompt = Strings.Get(keyboard ? Strings.UiAttractPromptKeys : Strings.UiAttractPrompt);
        float left = x;
        if (keyboard)
        {
            left += Glyphs.Cap(this, "Space", left, 866, 52) + 40;
        }
        else
        {
            Icons.TalkButton(this, new Vector2(left + 62, 866), 56, Shown);
            left += 176;
        }

        ScreenKit.Over(this, prompt, left, 866, 68, Palette.CloudWhite, 1180 - left, ScreenKit.Heavy);

        // A commander shout takes over the line under the action.
        if (_caption is not null && Shown < _captionUntil)
        {
            ScreenKit.Over(this, "\u201C" + _caption + "\u201D", left, 946, ScreenKit.Label, Palette.SkyBlue, 900);
        }

        PaintGlimpse(host);
        ScreenKit.Over(this, Strings.Get(Strings.UiAttractCredit), x, 1036, ScreenKit.Small, Palette.Dim);
    }

    // The score to beat, standing on the right: the best huge, the next two quiet under it.
    private void PaintGlimpse(IGameHost host)
    {
        var top = LeaderboardModel.Top(host.Board, false, host.Config);
        if (top.Count == 0)
        {
            return;
        }

        const float right = ScreenKit.Width - ScreenKit.Margin;
        const float left = 1330;
        ScreenKit.Surface(this, new Rect2(left - 34, 60, right - left + 68, 250 + (Math.Min(top.Count, 3) - 1) * 76), 0.82f, 26);
        string best = Strings.Format(Strings.UiAttractBest,
            ("score", Number(top[0].Score)), ("initials", top[0].Initials));
        ScreenKit.Text(this, Strings.Get(Strings.UiBoardTitle), left, 112, ScreenKit.Small, Palette.Dim, right - left, align: HorizontalAlignment.Left);
        ScreenKit.Text(this, best, left, 178, 68, Palette.Gold, right - left, ScreenKit.Heavy, HorizontalAlignment.Left);
        for (int i = 1; i < Math.Min(top.Count, 3); i++)
        {
            float y = 196 + (i * 76);
            DrawRect(new Rect2(left, y - 40, right - left, 1), ScreenKit.Fade(Palette.CloudWhite, 0.14f));
            ScreenKit.Text(this, (i + 1).ToString(CultureInfo.InvariantCulture), left, y, 40, Palette.Dim, 40, ScreenKit.Heavy, HorizontalAlignment.Left);
            ScreenKit.Text(this, top[i].Initials, left + 56, y, 52, Palette.CloudWhite, 240, ScreenKit.Heavy, HorizontalAlignment.Left);
            ScreenKit.Text(this, Number(top[i].Score), right, y, 52, Palette.CloudWhite, 200, ScreenKit.Heavy, HorizontalAlignment.Right);
        }
    }

    private static string Number(int score) => Math.Max(0, score).ToString("N0", CultureInfo.InvariantCulture);

    private void PaintCalibrate(IGameHost host, SessionView view)
    {
        var centre = new Vector2(1380, 540);
        double total = host.Config.CalibrateTimeoutSeconds;
        double left = view.PhaseTimeLeft ?? total;
        float progress = (float)Mathf.Clamp(1 - (left / total), 0, 1);
        ScreenKit.Glow(this, centre, new Vector2(760, 760), ScreenKit.Fade(Palette.Navy, 0.8f));
        DrawArc(centre, 210, 0, Mathf.Tau, 128, ScreenKit.Fade(Palette.CloudWhite, 0.14f), 8, true);
        DrawArc(centre, 210, -Mathf.Pi / 2, (-Mathf.Pi / 2) + (Mathf.Tau * progress), 128, Palette.Gold, 14, true);

        // A nearly flat level line: "quiet" without any words.
        for (int i = -9; i <= 9; i++)
        {
            float h = 5 + (7 * Mathf.Abs(Mathf.Sin(((float)Shown * 2) + i)));
            DrawRect(new Rect2(centre.X + (i * 17) - 4, centre.Y - h, 8, h * 2), Palette.CloudWhite);
        }

        // The sentence is one text; its dash is where it breaks.
        string[] parts = Strings.Get(Strings.UiCalibrate).Split(" \u2014 ", 2);
        ScreenKit.Over(this, parts[0], ScreenKit.Margin, 480, 170, Palette.CloudWhite, 940, ScreenKit.Heavy);
        if (parts.Length > 1)
        {
            ScreenKit.Over(this, parts[1], ScreenKit.Margin, 620, ScreenKit.Label, Palette.Dim, 900);
        }
    }
}

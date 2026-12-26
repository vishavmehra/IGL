using System;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Audio;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Idle screen for the queue, plus the "stay quiet" calibration prompt.</summary>
public sealed partial class AttractView : ScreenView
{
    private const double CaptionSeconds = 2.5;

    // Set by the export (project setting); empty in a dev run without it.
    private readonly string _version = ProjectSettings.GetSetting("application/config/version", "").AsString();

    private string? _caption;
    private double _captionUntil;

    protected override bool Owns(Phase phase) => phase is Phase.Attract or Phase.Calibrate or Phase.Reset;

    public override void _EnterTree() => VoiceLinePlayer.Started += OnLine;

    public override void _ExitTree() => VoiceLinePlayer.Started -= OnLine;

    private void OnLine(string lineId)
    {
        if (!Caption.IsTeammate(lineId))
        {
            _caption = Strings.Get(lineId);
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
        if (view.Phase != Phase.Attract)
        {
            ScreenKit.Backdrop(this);   // attract leaves the arena and its demo round visible
        }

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

        // The live demo is the background: only soft ink behind the two blocks of words.
        ScreenKit.Glow(this, new Vector2(240, 300), new Vector2(1500, 900), ScreenKit.Fade(Palette.Navy, 0.8f));
        ScreenKit.Glow(this, new Vector2(480, 820), new Vector2(1900, 760), ScreenKit.Fade(Palette.Navy, 0.85f));
        ScreenKit.Glow(this, new Vector2(1400, 1040), new Vector2(1700, 300), ScreenKit.Fade(Palette.Navy, 0.85f));
        ScreenKit.Over(this, "IGL", x - 8, 244, 440, Palette.CloudWhite, font: ScreenKit.Heavy);
        ScreenKit.Over(this, Strings.Get(Strings.UiAttractTag), x + 2, 486, 128, Palette.Gold, font: ScreenKit.Heavy);

        // What the game is, before the player decides to play; a commander shout borrows the line.
        const float goalY = 590;
        if (_caption is null || Shown >= _captionUntil)
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiAttractGoal), x + 4, goalY, ScreenKit.Label, Palette.CloudWhite, 1100);
        }

        // The second focus and the only action: the button and its words, two big lines.
        string prompt = Strings.Get(keyboard ? Strings.UiAttractPromptKeys : Strings.UiAttractPrompt);
        // Until the recogniser is loaded there is nothing to hold, so the action says so.
        float left = x;
        if (!keyboard && host.VoiceLoading)
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiAttractLoading), x, 750, 112, Palette.SkyBlue, 1100, ScreenKit.Heavy);
        }
        else
        {
            if (keyboard)
            {
                left += Glyphs.Cap(this, "Space", left, 750, 56) + 44;
            }
            else
            {
                Icons.TalkButton(this, new Vector2(left + 80, 750), 74, Shown);
                left += 220;
            }

            int cut = prompt.IndexOf(" AND ", StringComparison.Ordinal);
            string first = cut > 0 ? prompt[..cut] : prompt;
            int size = ScreenKit.FitSize(ScreenKit.Heavy, first, 144, 1180 - left);
            if (cut > 0)
            {
                ScreenKit.Over(this, first, left, 690, size, Palette.CloudWhite, font: ScreenKit.Heavy);
                ScreenKit.Over(this, prompt[(cut + 1)..], left, 690 + size, size, Palette.Gold, font: ScreenKit.Heavy);
            }
            else
            {
                ScreenKit.Over(this, first, left, 750, size, Palette.Gold, font: ScreenKit.Heavy);
            }
        }

        // A commander shout takes over the line under the action.
        if (_caption is not null && Shown < _captionUntil)
        {
            ScreenKit.Over(this, "\u201C" + _caption + "\u201D", x + 4, goalY, ScreenKit.Label, Palette.SkyBlue, 900);
        }

        PaintGlimpse(host);
        if (_version.Length > 0)
        {
            ScreenKit.Over(this, _version, ScreenKit.Width - x, 40, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Right);
        }
    }

    // The score to beat, as one line along the bottom right: nothing lies over the table or the tower.
    private void PaintGlimpse(IGameHost host)
    {
        var top = LeaderboardModel.Top(host.Board, false, host.Config);
        if (top.Count == 0)
        {
            return;
        }

        float right = ScreenKit.Width - ScreenKit.Margin;
        for (int i = Math.Min(top.Count, 3) - 1; i > 0; i--)
        {
            string entry = top[i].Initials + "  " + Number(top[i].Score);
            ScreenKit.Over(this, entry, right, 1016, 48, Palette.CloudWhite, 320, ScreenKit.Heavy, HorizontalAlignment.Right);
            right -= ScreenKit.Measure(ScreenKit.Heavy, entry, 48) + 14;
            string place = (i + 1).ToString(CultureInfo.InvariantCulture);
            ScreenKit.Over(this, place, right, 1018, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Right);
            right -= ScreenKit.Measure(ScreenKit.Bold, place, ScreenKit.Small) + 48;
        }

        string best = Strings.Format(Strings.UiAttractBest,
            ("score", Number(top[0].Score)), ("initials", top[0].Initials));
        ScreenKit.Over(this, best, right, 1016, 56, Palette.Gold, 620, ScreenKit.Heavy, HorizontalAlignment.Right);
        ScreenKit.Over(this, Strings.Get(Strings.UiBoardTitle), ScreenKit.Width - ScreenKit.Margin, 960, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Right);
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

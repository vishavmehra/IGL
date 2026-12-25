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
    private const float SidePixels = 540;
    private const float FocalPixels = 2338.8f; // the stage camera's, 26 degrees high on 1080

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
        ScreenKit.Over(this, "IGL", x - 8, 244, 440, Palette.CloudWhite, font: ScreenKit.Heavy);
        ScreenKit.Over(this, Strings.Get(Strings.UiAttractTag), x + 4, 480, ScreenKit.Title, Palette.Dim, font: ScreenKit.Heavy);

        // The second focus and the only action: the button and its words, two big lines.
        string prompt = Strings.Get(keyboard ? Strings.UiAttractPromptKeys : Strings.UiAttractPrompt);
        float left = x;
        if (keyboard)
        {
            left += Glyphs.Cap(this, "Space", left, 810, 56) + 44;
        }
        else
        {
            Icons.TalkButton(this, new Vector2(left + 80, 810), 74, Shown);
            left += 220;
        }

        int cut = prompt.IndexOf(" AND ", StringComparison.Ordinal);
        string first = cut > 0 ? prompt[..cut] : prompt;
        int size = ScreenKit.FitSize(ScreenKit.Heavy, first, 144, 1180 - left);
        if (cut > 0)
        {
            ScreenKit.Over(this, first, left, 750, size, Palette.CloudWhite, font: ScreenKit.Heavy);
            ScreenKit.Over(this, prompt[(cut + 1)..], left, 750 + size, size, Palette.Gold, font: ScreenKit.Heavy);
        }
        else
        {
            ScreenKit.Over(this, first, left, 810, size, Palette.Gold, font: ScreenKit.Heavy);
        }

        // A commander shout takes over the line under the action.
        if (_caption is not null && Shown < _captionUntil)
        {
            ScreenKit.Over(this, "\u201C" + _caption + "\u201D", left, 1014, ScreenKit.Label, Palette.SkyBlue, 900);
        }

        PaintGlimpse(host);
        if (_version.Length > 0)
        {
            ScreenKit.Over(this, _version, ScreenKit.Width - x, 1036, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Right);
        }
    }

    // The table stands to the right of the title: the camera is slid sideways, not turned.
    public override void _Process(double delta)
    {
        base._Process(delta);
        if (GetViewport().GetCamera3D() is not { } camera)
        {
            return;
        }

        bool aside = Visible && View?.Phase == Phase.Attract;
        float wanted = aside ? -SidePixels * camera.GlobalPosition.Length() / FocalPixels : 0;
        camera.HOffset = Motion.Reduced ? wanted : Mathf.Lerp(camera.HOffset, wanted, 1 - Mathf.Exp(-4 * (float)delta));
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
        const float left = 1310;
        ScreenKit.Glow(this, new Vector2(1700, 200), new Vector2(1200, 700), ScreenKit.Fade(Palette.Navy, 0.8f));
        string best = Strings.Format(Strings.UiAttractBest,
            ("score", Number(top[0].Score)), ("initials", top[0].Initials));
        ScreenKit.Over(this, Strings.Get(Strings.UiBoardTitle), left, 96, ScreenKit.Small, Palette.Dim, right - left);
        ScreenKit.Over(this, best, left, 166, 72, Palette.Gold, right - left, ScreenKit.Heavy);
        for (int i = 1; i < Math.Min(top.Count, 3); i++)
        {
            float y = 186 + (i * 76);
            DrawRect(new Rect2(left, y - 40, right - left, 2), ScreenKit.Fade(Palette.CloudWhite, 0.16f));
            ScreenKit.Over(this, (i + 1).ToString(CultureInfo.InvariantCulture), left, y, 40, Palette.Dim, 40, ScreenKit.Heavy);
            ScreenKit.Over(this, top[i].Initials, left + 56, y, 56, Palette.CloudWhite, 240, ScreenKit.Heavy);
            ScreenKit.Over(this, Number(top[i].Score), right, y, 56, Palette.CloudWhite, 200, ScreenKit.Heavy, HorizontalAlignment.Right);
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

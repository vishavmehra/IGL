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
        if (view.Phase != Phase.Attract)
        {
            ScreenKit.Backdrop(this);   // attract leaves the arena and its demo round visible
        }

        if (view.Phase == Phase.Reset)
        {
            return;   // a plain board for its second, instead of an empty map that looks broken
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
        var top = LeaderboardModel.Top(host.Board, false, host.Config);
        ScreenKit.Text(this, Strings.Get(Strings.UiAttractTag), 960, 220, 190, Palette.CloudWhite, font: ScreenKit.Heavy);
        DrawRect(new Rect2(760, 340, 400, 8), Palette.Gold);

        if (!keyboard && host.VoiceLoading)
        {
            ScreenKit.Text(this, Strings.Get(Strings.UiAttractLoading), 960, 660, 70, Palette.SkyBlue);
        }
        else
        {
            Icons.TalkButton(this, new Vector2(960, 550), 105, Shown);
            ScreenKit.Text(this, Strings.Get(keyboard ? Strings.UiAttractPromptKeys : Strings.UiAttractPrompt), 960, 780, 82, Palette.Gold, font: ScreenKit.Heavy);
        }

        // A commander shout briefly takes over the line that otherwise shows the score to beat.
        bool showCaption = _caption is not null && Shown < _captionUntil;
        if (showCaption)
        {
            ScreenKit.Text(this, "\u201C" + _caption + "\u201D", 960, 910, 60, Palette.SkyBlue);
        }
        else if (top.Count > 0)
        {
            string best = Strings.Format(Strings.UiAttractBest,
                ("score", System.Math.Max(0, top[0].Score).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)),
                ("initials", top[0].Initials));
            ScreenKit.Panel(this, new Rect2(460, 865, 1000, 90), ScreenKit.Fade(Palette.ZoneOutline, 0.7f), Palette.Gold);
            ScreenKit.Text(this, best, 960, 910, 48, Palette.CloudWhite, 940);
        }

        ScreenKit.Text(this, Strings.Get(Strings.UiAttractCredit), 960, 1015, 28, ScreenKit.Fade(Palette.CloudWhite, 0.6f));
    }

    private void PaintCalibrate(IGameHost host, SessionView view)
    {
        var centre = new Vector2(960, 420);
        double total = host.Config.CalibrateTimeoutSeconds;
        double left = view.PhaseTimeLeft ?? total;
        float progress = (float)Mathf.Clamp(1 - left / total, 0, 1);
        DrawArc(centre, 170, 0, Mathf.Tau, 96, Palette.ZoneOutline, 18, true);
        DrawArc(centre, 170, -Mathf.Pi / 2, -Mathf.Pi / 2 + Mathf.Tau * progress, 96, Palette.SkyBlue, 18, true);

        // A nearly flat level line: "quiet" without any words.
        for (int i = -6; i <= 6; i++)
        {
            float h = 10 + 8 * Mathf.Abs(Mathf.Sin((float)Shown * 2 + i));
            DrawRect(new Rect2(centre.X + i * 20 - 5, centre.Y - h, 10, h * 2), Palette.CloudWhite);
        }

        ScreenKit.Text(this, Strings.Get(Strings.UiCalibrate), 960, 720, 80, Palette.CloudWhite, font: ScreenKit.Heavy);
    }
}

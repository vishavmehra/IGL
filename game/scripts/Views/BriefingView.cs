using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Three example calls in huge type, each with a picture of what it does (content.md 6).</summary>
public sealed partial class BriefingView : ScreenView
{
    private const float CardWidth = 540;
    private const float CardTop = 360;

    protected override bool Owns(Phase phase) => phase == Phase.Briefing;

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        ScreenKit.Text(this, Strings.Get(Strings.UiBriefTitle), 960, 150, 130, Palette.Gold, font: ScreenKit.Heavy);
        ScreenKit.Text(this, Strings.Get(Strings.UiBriefLine), 960, 280, 56, Palette.CloudWhite);

        // Spot: enemies on a zone.
        Card(0, Strings.UiBriefEx1, Palette.SignalRed);
        Icons.Enemy(this, new Vector2(CardX(0) - 80, 510), 62);
        Icons.Enemy(this, new Vector2(CardX(0) + 80, 510), 62);

        // Rotate: the squad moves.
        Card(1, Strings.UiBriefEx2, Palette.SkyBlue);
        Icons.Friendly(this, new Vector2(CardX(1) - 150, 510), 50);
        Icons.Arrow(this, new Vector2(CardX(1) - 70, 510), new Vector2(CardX(1) + 170, 510), 26, Palette.SkyBlue);

        // Hold: the squad stays.
        Card(2, Strings.UiBriefEx3, Palette.Mint);
        Icons.Shield(this, new Vector2(CardX(2), 505), 80, Palette.Mint);
        Icons.Friendly(this, new Vector2(CardX(2), 500), 36);

        ScreenKit.Panel(this, new Rect2(410, 835, 1100, 130), ScreenKit.Fade(Palette.ZoneOutline, 0.8f), Palette.SkyBlue, 4);
        Icons.TalkButton(this, new Vector2(495, 900), 36, Shown);
        ScreenKit.Text(this, Strings.Get(Strings.UiBriefPtt), 1000, 900, 56, Palette.CloudWhite, 880);

        double total = host.Config.BriefingSeconds;
        ScreenKit.TimeBar(this, new Rect2(410, 995, 1100, 14), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private static float CardX(int index) => 960 + (index - 1) * (CardWidth + 50);

    private void Card(int index, string textId, Color accent)
    {
        var rect = new Rect2(CardX(index) - CardWidth / 2, CardTop, CardWidth, 420);
        ScreenKit.Panel(this, rect, ScreenKit.Fade(Palette.ZoneOutline, 0.55f), accent, 5, 36);
        ScreenKit.Text(this, Strings.Get(textId), CardX(index), 690, 74, Palette.CloudWhite, CardWidth - 50, ScreenKit.Heavy);
    }
}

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
        bool keys = view.KeyboardMode;
        Card(0, Strings.UiBriefEx1, Strings.UiBriefKey1, keys, Palette.SignalRed);
        Icons.Enemy(this, new Vector2(CardX(0) - 80, 510), 62);
        Icons.Enemy(this, new Vector2(CardX(0) + 80, 510), 62);

        // Rotate: the squad moves.
        Card(1, Strings.UiBriefEx2, Strings.UiBriefKey2, keys, Palette.SkyBlue);
        Icons.Friendly(this, new Vector2(CardX(1) - 150, 510), 50);
        Icons.Arrow(this, new Vector2(CardX(1) - 70, 510), new Vector2(CardX(1) + 170, 510), 26, Palette.SkyBlue);

        // Hold: the squad stays.
        Card(2, Strings.UiBriefEx3, Strings.UiBriefKey3, keys, Palette.Mint);
        Icons.Shield(this, new Vector2(CardX(2), 505), 80, Palette.Mint);
        Icons.Friendly(this, new Vector2(CardX(2), 500), 36);

        ScreenKit.Panel(this, new Rect2(410, 835, 1100, 130), ScreenKit.Fade(Palette.ZoneOutline, 0.8f), Palette.SkyBlue, 4);
        if (keys)
        {
            ScreenKit.Text(this, Strings.Get(Strings.UiBriefKeys), 960, 900, 52, Palette.CloudWhite, 1040);
        }
        else
        {
            Icons.TalkButton(this, new Vector2(495, 900), 36, Shown);
            ScreenKit.Text(this, Strings.Get(Strings.UiBriefPtt), 1000, 900, 56, Palette.CloudWhite, 880);
        }

        double total = host.Config.BriefingSeconds;
        ScreenKit.TimeBar(this, new Rect2(410, 995, 1100, 14), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private static float CardX(int index) => 960 + (index - 1) * (CardWidth + 50);

    // Keyboard mode: the key to press is the big line, with the call it stands for underneath.
    private void Card(int index, string sayId, string keyId, bool keys, Color accent)
    {
        var rect = new Rect2(CardX(index) - CardWidth / 2, CardTop, CardWidth, 420);
        ScreenKit.Panel(this, rect, ScreenKit.Fade(Palette.ZoneOutline, 0.55f), accent, 5, 36);
        ScreenKit.Text(this, Strings.Get(keys ? keyId : sayId), CardX(index), keys ? 660 : 690, 74, Palette.CloudWhite,
            CardWidth - 50, ScreenKit.Heavy);
        if (keys)
        {
            ScreenKit.Text(this, Strings.Get(sayId), CardX(index), 735, 42, Palette.Gold, CardWidth - 50);
        }
    }
}

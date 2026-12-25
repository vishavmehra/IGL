using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Three moments of play, shown rather than told (content.md 6).</summary>
public sealed partial class BriefingView : ScreenView
{
    private const double Stagger = 0.25;
    private const float TileY = 560;
    private const float SayY = 770;

    protected override bool Owns(Phase phase) => phase == Phase.Briefing;

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        const float x = ScreenKit.Margin;
        bool keys = view.KeyboardMode;
        ScreenKit.Over(this, Strings.Get(Strings.UiBriefTitle), x, 150, 176, Palette.CloudWhite, 1400, ScreenKit.Heavy);
        ScreenKit.Over(this, Strings.Get(Strings.UiBriefLine), x, 272, ScreenKit.Label, Palette.Gold, 1400);

        // Spot, then move, then hold: the pieces step down to the right like a sentence being read.
        for (int i = 0; i < 3; i++)
        {
            float t = Motion.At(Shown, 0.1 + (i * Stagger), 0.45);
            if (t > 0)
            {
                Moment(i, t, keys);
            }
        }

        if (keys)
        {
            Glyphs.KeyLine(this, Strings.Get(Strings.UiBriefKeys), x, 996, ScreenKit.Label, Palette.CloudWhite);
        }
        else
        {
            Icons.TalkButton(this, new Vector2(x + 40, 990), 36, Shown);
            ScreenKit.Over(this, Strings.Get(Strings.UiBriefPtt), x + 116, 990, 52, Palette.CloudWhite, 1100);
        }

        double total = host.Config.BriefingSeconds;
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private void Moment(int index, float t, bool keys)
    {
        float alpha = Motion.Out(t);
        var at = new Vector2(360 + (index * 600), TileY + ((index - 1) * 24) + Motion.Rise(t));
        var centre = at;
        DrawSetTransform(centre, 0, new Vector2(1.1f, 1.1f));
        at = Vector2.Zero;
        Island(at, alpha);
        var white = ScreenKit.Fade(Palette.CloudWhite, alpha);
        switch (index)
        {
            case 0: // cloud parts and two red figures stand there
                Figure(at + new Vector2(-55, -16), Palette.SignalRed, alpha);
                Figure(at + new Vector2(55, 8), Palette.SignalRed, alpha);
                Icons.Enemy(this, at + new Vector2(-55, -170), 24);
                Icons.Enemy(this, at + new Vector2(55, -146), 24);
                ScreenKit.Glow(this, at + new Vector2(-230, 20), new Vector2(230, 110), ScreenKit.Fade(Palette.CloudWhite, 0.55f * alpha));
                ScreenKit.Glow(this, at + new Vector2(230, -10), new Vector2(230, 110), ScreenKit.Fade(Palette.CloudWhite, 0.55f * alpha));
                break;
            case 1: // your piece walks
                Figure(at + new Vector2(-110, 6), Palette.SkyBlue, alpha);
                for (int i = 0; i < 4; i++)
                {
                    float phase = Motion.Reduced ? 1 : Mathf.PosMod((float)(Shown * 1.2) - (i * 0.25f), 1);
                    var p = at + new Vector2(-40 + (i * 48), 4 - (i * 5));
                    DrawPolyline(new[] { p + new Vector2(-10, -22), p + new Vector2(12, 0), p + new Vector2(-10, 22) },
                        ScreenKit.Fade(Palette.SkyBlue, alpha * (0.35f + (0.65f * phase))), 11, true);
                }

                break;
            default: // your piece stands behind a shield
                Figure(at + new Vector2(0, 2), Palette.SkyBlue, alpha);
                DrawArc(at + new Vector2(0, -10), 120, -0.2f, Mathf.Pi + 0.2f, 40, ScreenKit.Fade(Palette.Mint, alpha), 10, true);
                Icons.Shield(this, at + new Vector2(96, -110), 36, ScreenKit.Fade(Palette.Mint, alpha));
                break;
        }

        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        at = centre;
        // All three captions share one baseline, however the islands step.
        float y = SayY;
        string say = Strings.Get(index switch { 0 => Strings.UiBriefEx1, 1 => Strings.UiBriefEx2, _ => Strings.UiBriefEx3 });
        string note = Strings.Get(index switch { 0 => Strings.UiBriefSub1, 1 => Strings.UiBriefSub2, _ => Strings.UiBriefSub3 });
        var quiet = ScreenKit.Fade(Palette.Dim, alpha);
        if (keys)
        {
            // Keyboard mode: the key to press is the big line, with the call it stands for underneath.
            string key = Strings.Get(index switch { 0 => Strings.UiBriefKey1, 1 => Strings.UiBriefKey2, _ => Strings.UiBriefKey3 });
            ScreenKit.Over(this, key, at.X, y, 96, white, 500, ScreenKit.Heavy, HorizontalAlignment.Center);
            ScreenKit.Over(this, say, at.X, y + 72, ScreenKit.Label, ScreenKit.Fade(Palette.Gold, alpha), 500, align: HorizontalAlignment.Center);
            ScreenKit.Over(this, note, at.X, y + 120, ScreenKit.Body, quiet, 500, align: HorizontalAlignment.Center);
        }
        else
        {
            ScreenKit.Over(this, say, at.X, y + 14, 112, white, 500, ScreenKit.Heavy, HorizontalAlignment.Center);
            ScreenKit.Over(this, note, at.X, y + 100, ScreenKit.Body, quiet, 500, align: HorizontalAlignment.Center);
        }
    }

    // A floating stone slab: the table in miniature.
    private void Island(Vector2 at, float alpha)
    {
        ScreenKit.Glow(this, at + new Vector2(0, 90), new Vector2(560, 180), ScreenKit.Fade(Palette.Navy, 0.6f * alpha));
        var side = ScreenKit.Fade(new Color("3b4060"), alpha);
        var shade = ScreenKit.Fade(new Color("262b48"), alpha);
        var top = ScreenKit.Fade(new Color("8b8790"), alpha);
        DrawColoredPolygon(new[] { at + new Vector2(-220, 0), at + new Vector2(0, 68), at + new Vector2(0, 132), at + new Vector2(-150, 74) }, side);
        DrawColoredPolygon(new[] { at + new Vector2(0, 68), at + new Vector2(220, 0), at + new Vector2(150, 74), at + new Vector2(0, 132) }, shade);
        DrawColoredPolygon(new[] { at + new Vector2(-220, 0), at + new Vector2(0, -68), at + new Vector2(220, 0), at + new Vector2(0, 68) }, top);
        DrawPolyline(new[] { at + new Vector2(-220, 0), at + new Vector2(0, -68), at + new Vector2(220, 0) }, ScreenKit.Fade(Palette.Warm, 0.7f * alpha), 2.5f, true);
    }

    // A painted game piece: base, body, head, with a long low-sun shadow.
    private void Figure(Vector2 foot, Color colour, float alpha)
    {
        ScreenKit.Glow(this, foot + new Vector2(46, 8), new Vector2(150, 36), ScreenKit.Fade(Palette.Navy, 0.75f * alpha));
        var dark = ScreenKit.Fade(colour.Darkened(0.35f), alpha);
        var lit = ScreenKit.Fade(colour, alpha);
        DrawColoredPolygon(new[] { foot + new Vector2(-34, 0), foot + new Vector2(-17, -12), foot + new Vector2(17, -12), foot + new Vector2(34, 0), foot + new Vector2(17, 12), foot + new Vector2(-17, 12) }, dark);
        DrawColoredPolygon(new[] { foot + new Vector2(-28, 0), foot + new Vector2(-14, -66), foot + new Vector2(14, -66), foot + new Vector2(28, 0) }, dark);
        DrawColoredPolygon(new[] { foot + new Vector2(-28, 0), foot + new Vector2(-14, -66), foot + new Vector2(2, -66), foot + new Vector2(2, 0) }, lit);
        DrawCircle(foot + new Vector2(0, -84), 24, dark);
        DrawCircle(foot + new Vector2(-4, -88), 18, lit);
        DrawArc(foot + new Vector2(0, -84), 23, Mathf.Pi * 0.75f, Mathf.Pi * 1.5f, 16, ScreenKit.Fade(Palette.Warm, alpha), 3, true);
    }
}

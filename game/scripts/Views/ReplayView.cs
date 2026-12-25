using System;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>
/// The best call played back on a schematic of the arena: enemies appear, the call is spoken
/// (recorded audio when the host has it, captions always), the squad answers.
/// </summary>
public sealed partial class ReplayView : ScreenView
{
    private const double LoopSeconds = 4.5;
    private const double SpeakAt = 0.8;
    private const double AnswerAt = 1.9;

    // Schematic placement: the 1920x1080 arena scaled into the lower right.
    private const float MapScale = 0.28f;
    private static readonly Vector2 MapOrigin = new(1320, 760);

    private AudioStreamPlayer? _player;
    private bool _spoken;

    /// <summary>Zone centres in arena pixels; null means ask the host's arena.</summary>
    public Func<ZoneId, ArenaPoint>? ZoneCentres { get; set; }

    protected override bool Owns(Phase phase) => phase == Phase.Replay;

    protected override void Entered() => _spoken = false;

    protected override void Left()
    {
        // Visitors' voices stay only as long as the screen that plays them.
        if (_player is not null)
        {
            _player.Stop();
            _player.Stream = null;
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible || _spoken || Shown < SpeakAt || View?.Result?.BestCall is not { } best)
        {
            return;
        }

        _spoken = true;
        if (Host?.ReplayAudio?.ClipFor(best.OnsetAt) is { } clip)
        {
            if (_player is null)
            {
                _player = new AudioStreamPlayer();
                AddChild(_player);
            }

            _player.Stream = clip;
            _player.Play();
        }
    }

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this, 0.45f);
        CallRecord? best = view.Result?.BestCall;
        PaintMap(host, best?.Said);
        const float x = ScreenKit.Margin;
        double t = Shown % LoopSeconds;

        if (best is null)
        {
            // Nothing to replay: encourage, without praise for a call never made.
            ScreenKit.Over(this, Strings.Get(Strings.UiReplayNoCall), x, 220, 140, Palette.CloudWhite, 1600, ScreenKit.Heavy);
        }
        else
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiReplayTitle), x + 8, 110, 64, Palette.Gold, font: ScreenKit.Heavy);
            float said = Motion.At(t, SpeakAt, 0.3);
            PaintVoice(new Rect2(x, 760, 860, 120), t);

            // The words are the hero: they stay once spoken, and each loop strikes them again.
            float alpha = Shown < SpeakAt ? 0 : 0.35f + (0.65f * (t >= SpeakAt ? Motion.Out(said) : 1));
            string words = "\u201C" + CallText.Phrase(best) + "\u201D";
            ScreenKit.Over(this, words, x - 6, 270 + Motion.Rise(said, 30), 260, ScreenKit.Fade(Palette.CloudWhite, alpha), 1500, ScreenKit.Heavy);
            if (Shown >= AnswerAt && t >= AnswerAt)
            {
                PaintReply(best, Motion.At(t, AnswerAt, 0.3));
            }
        }

        double total = host.Config.ReplayMaxSeconds;
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    // A drawn voice print, not the recording's samples: it moves while the call is playing.
    private void PaintVoice(Rect2 area, double t)
    {
        const int bars = 88;
        float step = area.Size.X / bars;
        float played = Mathf.Clamp((float)((t - SpeakAt) / (AnswerAt - SpeakAt)), 0, 1);
        for (int i = 0; i < bars; i++)
        {
            float u = (float)i / bars;
            float shape = Mathf.Abs(Mathf.Sin(u * 23) * Mathf.Sin((u * 7) + 1)) * Mathf.Sin(u * Mathf.Pi);
            float h = 8 + (shape * area.Size.Y);
            var colour = u < played ? Palette.Gold : ScreenKit.Fade(Palette.CloudWhite, 0.22f);
            DrawRect(new Rect2(area.Position.X + (i * step), area.GetCenter().Y - (h / 2), step - 5, h), colour);
        }
    }

    private void PaintReply(CallRecord best, float t)
    {
        bool close = best.Verdict == CallVerdict.Adjacent;
        BotId bot = close ? BotId.Echo : BotId.Nova;
        string line = Strings.Get(close ? "VL_CALL_CLOSE_ECHO" : "VL_CALL_OK_NOVA");
        float alpha = Motion.Out(t);
        float y = 976 + Motion.Rise(t, 24);
        float width = ScreenKit.Measure(ScreenKit.Heavy, line, 72);
        ScreenKit.Surface(this, new Rect2(ScreenKit.Margin, y - 60, Mathf.Min(width + 210, 1060), 120), 0.92f * alpha, 60);
        Glyphs.Emblem(this, bot, new Vector2(ScreenKit.Margin + 66, y), 44);
        ScreenKit.Text(this, line, ScreenKit.Margin + 140, y, 72, ScreenKit.Fade(Palette.CloudWhite, alpha), 850, ScreenKit.Heavy, HorizontalAlignment.Left);
    }

    // A small plan in the corner (the 3D table takes the middle): where the call pointed, and what answered.
    private void PaintMap(IGameHost host, ZoneId? focus)
    {
        double t = Shown % LoopSeconds;
        Func<ZoneId, ArenaPoint> centres = ZoneCentres ?? host.Arena.Center;
        var hub = MapOrigin + (new Vector2(960, 470) * MapScale);
        ScreenKit.Glow(this, hub, new Vector2(760, 480), ScreenKit.Fade(Palette.Navy, 0.85f));
        DrawColoredPolygon(new[] { hub + new Vector2(-250, 0), hub + new Vector2(0, -115), hub + new Vector2(250, 0), hub + new Vector2(0, 115) }, new Color("333a5c"));
        DrawColoredPolygon(new[] { hub + new Vector2(-250, 0), hub + new Vector2(0, 115), hub + new Vector2(250, 0), hub + new Vector2(0, 140) }, new Color("1d2242"));
        Vector2 marked = Vector2.Zero;
        foreach (ZoneId zone in Enum.GetValues<ZoneId>())
        {
            ArenaPoint c = centres(zone);
            var at = MapOrigin + (new Vector2((float)c.X, (float)c.Y) * MapScale);
            if (zone == focus)
            {
                marked = at;
                continue;
            }

            DrawSetTransform(at, 0, new Vector2(1, 0.5f));
            DrawCircle(Vector2.Zero, 24, new Color("575c78"));
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        }

        if (focus is not { } lit)
        {
            return;
        }

        // Drawn last, so nothing sits on the zone or its name.
        DrawSetTransform(marked, 0, new Vector2(1, 0.5f));
        DrawCircle(Vector2.Zero, 48, new Color("a79f94"));
        float ring = (float)(t % 1.0);
        DrawArc(Vector2.Zero, 48 + (ring * 40), 0, Mathf.Tau, 48, ScreenKit.Fade(Palette.SignalRed, 1 - ring), 7, true);
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
        if (t >= AnswerAt)
        {
            Icons.Check(this, marked - new Vector2(0, 28), 26, Palette.Mint);
        }
        else
        {
            Icons.Enemy(this, marked - new Vector2(0, 28), 22);
        }

        ScreenKit.Over(this, Strings.Get("ZONE_" + lit), marked.X, marked.Y + 56, 56, Palette.CloudWhite, 340, ScreenKit.Heavy, HorizontalAlignment.Center);
    }
}

using System;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Session;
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

    // Schematic placement: the 1920x1080 arena scaled into the area under the title.
    private const float MapScale = 0.85f;
    private static readonly Vector2 MapOrigin = new(72, 125);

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
        // No backdrop or schematic: Playback/StageFeed replays the moment on the arena underneath.
        CallRecord? best = view.Result?.BestCall;
        if (best is not null)
        {
            ScreenKit.Text(this, Strings.Get(Strings.UiReplayTitle), 960, 110, 96, Palette.Gold, font: ScreenKit.Heavy);
        }

        if (best is null)
        {
            // Nothing to replay: encourage, without praise for a call never made.
            Caption(Strings.Get(Strings.UiReplayNoCall), Palette.SkyBlue);
        }
        else if (Shown % LoopSeconds >= AnswerAt)
        {
            string line = best.Verdict == CallVerdict.Adjacent ? "VL_CALL_CLOSE_ECHO" : "VL_CALL_OK_NOVA";
            Caption(Strings.Get(line), Palette.SkyBlue);
        }
        else if (Shown % LoopSeconds >= SpeakAt)
        {
            Caption("\u201C" + CallText.Phrase(best) + "\u201D", Palette.CloudWhite);
        }

        double total = host.Config.ReplayMaxSeconds;
        ScreenKit.TimeBar(this, new Rect2(410, 1010, 1100, 12), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private void Caption(string text, Color border)
    {
        ScreenKit.Panel(this, new Rect2(360, 850, 1200, 130), Palette.Navy, border, 5, 36);
        ScreenKit.Text(this, text, 960, 915, 72, Palette.CloudWhite, 1080, ScreenKit.Heavy);
    }

    private void PaintMap(IGameHost host, ZoneId? focus)
    {
        double t = Shown % LoopSeconds;
        Func<ZoneId, ArenaPoint> centres = ZoneCentres ?? host.Arena.Center;
        foreach (ZoneId zone in Enum.GetValues<ZoneId>())
        {
            ArenaPoint c = centres(zone);
            Vector2 at = MapOrigin + new Vector2((float)c.X, (float)c.Y) * MapScale;
            bool lit = zone == focus;
            var rect = new Rect2(at - new Vector2(100, 52), new Vector2(200, 104));
            ScreenKit.Panel(this, rect, ScreenKit.Fade(lit ? Palette.SignalRed : Palette.ZoneOutline, lit ? 0.22f : 0.6f),
                lit ? Palette.CloudWhite : Palette.ZoneOutline, lit ? 5 : 3, 16);
            ScreenKit.Text(this, Strings.Get("ZONE_" + zone), at.X, lit ? at.Y + 26 : at.Y, lit ? 40 : 34, Palette.CloudWhite, 180);
            if (!lit)
            {
                continue;
            }

            float ring = (float)(t % 1.0);
            DrawArc(at, 40 + ring * 100, 0, Mathf.Tau, 64, ScreenKit.Fade(Palette.SignalRed, 1 - ring), 6, true);
            if (t >= AnswerAt)
            {
                Icons.Check(this, at - new Vector2(0, 18), 30, Palette.Mint);
            }
            else
            {
                Icons.Enemy(this, at - new Vector2(0, 18), 24);
            }
        }
    }
}

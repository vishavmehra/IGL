using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>
/// The replay's frame: a title and the time left. Playback/StageFeed replays the moment on the real
/// table underneath, and the HUD shows the words, the squad's answers and plays the player's voice.
/// </summary>
public sealed partial class ReplayView : ScreenView
{
    protected override bool Owns(Phase phase) => phase == Phase.Replay;

    protected override void Paint(IGameHost host, SessionView view)
    {
        const float x = ScreenKit.Margin;
        float t = Motion.At(Shown, 0, 0.35);

        // Top left, clear of the tower in the middle and the score on the right.
        ScreenKit.Glow(this, new Vector2(300, 80), new Vector2(1000, 300), ScreenKit.Fade(Palette.Navy, 0.75f));
        string title = Strings.Get(view.Result?.BestCall is null ? Strings.UiReplayNoCall : Strings.UiReplayTitle);
        ScreenKit.Over(this, title, x, 132 + Motion.Rise(t, -24), 96, ScreenKit.Fade(Palette.Gold, Motion.Out(t)), 660, ScreenKit.Heavy);

        double total = host.Config.ReplayMaxSeconds;
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }
}

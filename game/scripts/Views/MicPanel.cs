using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Speech;

namespace IGL.Game.Views;

/// <summary>Staff mic test: level, floor, device and last heard text.</summary>
public sealed partial class MicPanel : Control, IGameView
{
    /// <summary>Null when there is no live microphone source.</summary>
    public void Setup(IMicMonitor? mic)
    {
    }

    public void Bind(IGameHost host)
    {
    }

    public void OnEvent(GameEvent e)
    {
    }

    public void Refresh(SessionView view)
    {
    }
}

using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Audio;

/// <summary>Quiet background music; silent while the microphone calibrates.</summary>
public sealed partial class MusicPlayer : Node, IGameView
{
    public void SetDucked(bool ducked)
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

using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Boot;

/// <summary>One line per session in user://sessions.log. No audio, no text heard, no initials.</summary>
public sealed partial class SessionLog : Node, IGameView
{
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

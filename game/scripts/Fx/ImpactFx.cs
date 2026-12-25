using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Fx;

/// <summary>Short visual reactions to calls, orders and fights.</summary>
public sealed partial class ImpactFx : Control, IGameView
{
    /// <summary>Set from Settings: no shake, flashes or fast movement.</summary>
    public bool ReducedMotion { get; set; }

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

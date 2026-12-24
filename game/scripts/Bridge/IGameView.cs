using IGL.Core.Session;

namespace IGL.Game.Bridge;

/// <summary>Draws what Core reports. Views never compute points, odds, verdicts or parsing.</summary>
public interface IGameView
{
    /// <summary>Called once, after the view is in the scene tree.</summary>
    void Bind(IGameHost host);

    /// <summary>One-off changes. All events of a tick arrive before that tick's Refresh.</summary>
    void OnEvent(GameEvent e);

    /// <summary>Continuous items (timers, positions), once per logic tick.</summary>
    void Refresh(SessionView view);
}

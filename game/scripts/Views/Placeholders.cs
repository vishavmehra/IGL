// Temporary stand-ins so the shell builds before the views land. Delete this file when merging them.
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views
{
    public sealed partial class AttractView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class BriefingView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class ResultView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class ReplayView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class InitialsView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class LeaderboardShowView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class StaffOverlay : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }
}

namespace IGL.Game.Board
{
    public sealed partial class LeaderboardWindow : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }
}

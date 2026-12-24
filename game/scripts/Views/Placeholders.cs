// Temporary stand-ins so the shell builds before the views land. Delete this file when merging them.
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views
{
    public sealed partial class ArenaView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class EnemyView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    public sealed partial class SquadView : Control, IGameView
    {
        public void Bind(IGameHost host) => MouseFilter = MouseFilterEnum.Ignore;
        public void OnEvent(GameEvent e) { }
        public void Refresh(SessionView view) { }
    }

    // Shows just enough to check the shell by eye.
    public sealed partial class HudView : Control, IGameView
    {
        private readonly Label _status = UiFactory.Label("");
        private (Phase, bool)? _shown;

        public void Bind(IGameHost host)
        {
            MouseFilter = MouseFilterEnum.Ignore;
            AddChild(_status);
        }

        public void OnEvent(GameEvent e) { }

        public void Refresh(SessionView view)
        {
            if (_shown != (view.Phase, view.KeyboardMode))
            {
                _shown = (view.Phase, view.KeyboardMode);
                _status.Text = view.Phase + (view.KeyboardMode ? "  (keyboard)" : "");
            }
        }
    }
}

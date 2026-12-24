using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>A full-screen view that is visible only in its own phase.</summary>
public abstract partial class ScreenView : Control, IGameView
{
    protected IGameHost? Host { get; private set; }

    protected SessionView? View { get; private set; }

    /// <summary>Seconds since this screen appeared; drives animation only, never rules.</summary>
    protected double Shown { get; private set; }

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void Bind(IGameHost host) => Host = host;

    public virtual void OnEvent(GameEvent e)
    {
    }

    public void Refresh(SessionView view)
    {
        View = view;
        bool mine = Owns(view.Phase);
        if (mine != Visible)
        {
            Visible = mine;
            Shown = 0;
            if (mine)
            {
                Entered();
            }
            else
            {
                Left();
            }
        }

        if (mine)
        {
            Refreshed(view);
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        Shown += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (Host is not null && View is not null)
        {
            Paint(Host, View);
        }
    }

    protected abstract bool Owns(Phase phase);

    protected abstract void Paint(IGameHost host, SessionView view);

    /// <summary>Once per logic tick while this screen's phase lasts.</summary>
    protected virtual void Refreshed(SessionView view)
    {
    }

    protected virtual void Entered()
    {
    }

    protected virtual void Left()
    {
    }
}

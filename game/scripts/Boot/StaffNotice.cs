using Godot;
using IGL.Game.Views;

namespace IGL.Game.Boot;

/// <summary>A short answer to a staff key, drawn like the clear-board question and above every screen.</summary>
public sealed partial class StaffNotice : Control
{
    private string _text = "";
    private double _total;
    private double _left;

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 101;
        Visible = false;
    }

    public void Say(string text, double seconds)
    {
        _text = text;
        _total = _left = seconds;
        Visible = true;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!Visible)
        {
            return;
        }

        _left -= delta;
        Visible = _left > 0;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // Lower than the clear-board box, so the two never hide each other.
        ScreenKit.Panel(this, new Rect2(360, 700, 1200, 160), Palette.Navy, Palette.SignalRed, 8, 24);
        ScreenKit.Text(this, _text, 960, 765, 56, Palette.CloudWhite, 1100, ScreenKit.Heavy);
        ScreenKit.TimeBar(this, new Rect2(460, 825, 1000, 12), _left / _total, Palette.SignalRed);
    }
}

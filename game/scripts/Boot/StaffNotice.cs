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
        ScreenKit.Surface(this, new Rect2(460, 704, 1000, 150), 0.96f, 28);
        ScreenKit.Text(this, _text, 960, 762, 64, Palette.CloudWhite, 920, ScreenKit.Heavy);
        ScreenKit.TimeBar(this, new Rect2(560, 822, 800, 8), _left / _total, Palette.Gold);
    }
}

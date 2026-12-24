using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Boot;

/// <summary>
/// booth-ops.md 3. Mic test (M), mic cycling (D) and board screen (S) are left unhandled so the
/// overlay and board window can take them.
/// </summary>
public sealed partial class StaffHotkeys : Node
{
    private CoreHost _host = null!;
    private double _clearArmedAt = double.NegativeInfinity;
    private double _quitArmedAt = double.NegativeInfinity;

    public void Setup(CoreHost host) => _host = host;

    public static void ToggleFullscreen()
    {
        bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(
            full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
    }

    // _Input, not unhandled: staff keys must work even while a text box or a screen has focus.
    public override void _Input(Godot.InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (key.Keycode == Key.F11)
        {
            ToggleFullscreen();
        }
        else if (!key.CtrlPressed || !key.ShiftPressed)
        {
            return;
        }
        else
        {
            switch (key.Keycode)
            {
                case Key.R:
                    Staff(StaffCommandId.Reset);
                    break;
                case Key.L:
                    if (Confirmed(ref _clearArmedAt, "clear today's leaderboard"))
                    {
                        Staff(StaffCommandId.ClearBoard);
                    }

                    break;
                case Key.I:
                    Staff(StaffCommandId.RemoveLastEntry);
                    break;
                case Key.K:
                    Staff(StaffCommandId.ToggleKeyboardMode);
                    break;
                case Key.Q:
                    if (Confirmed(ref _quitArmedAt, "quit"))
                    {
                        _host.Shutdown();
                        GetTree().Quit();
                    }

                    break;
                default:
                    return;
            }
        }

        GetViewport().SetInputAsHandled();
    }

    private void Staff(StaffCommandId command) => _host.Send(at => new StaffCommand(at, command));

    private bool Confirmed(ref double armedAt, string action)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now - armedAt <= _host.Config.StaffConfirmSeconds)
        {
            armedAt = double.NegativeInfinity;
            return true;
        }

        armedAt = now;
        GD.Print($"Press again to {action}.");
        return false;
    }
}

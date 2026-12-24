using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Boot;

/// <summary>
/// booth-ops.md 3: R, I, K, Q and F11. StaffOverlay owns clearing the board (L, with its on-screen
/// confirmation), the key list (M) and the board screen (S). Mic cycling (D) waits for the microphone.
/// </summary>
public sealed partial class StaffHotkeys : Node
{
    private CoreHost _host = null!;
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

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
    // Not in Strings yet: another agent owns those files this wave.
    private const string QuitAgain = "Press Q again to quit";
    private const string Removed = "Last leaderboard entry removed";
    private const string NothingToRemove = "No leaderboard entry to remove";
    private const double RemovedSeconds = 2;

    private readonly StaffNotice _notice = new();
    private CoreHost _host = null!;
    private double _quitArmedAt = double.NegativeInfinity;

    public void Setup(CoreHost host) => _host = host;

    public override void _Ready() => AddChild(_notice);

    /// <summary>Puts the game window back on the monitor staff moved it to, if it is still there.</summary>
    public static void RestoreGameScreen(int screen)
    {
        if (screen >= 0 && screen < DisplayServer.GetScreenCount() && screen != DisplayServer.WindowGetCurrentScreen())
        {
            DisplayServer.WindowSetCurrentScreen(screen);   // VERIFY IN GODOT: with two monitors
        }
    }

    /// <summary>Returns whether the window is fullscreen afterwards.</summary>
    public static bool ToggleFullscreen()
    {
        bool full = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(
            full ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        return !full;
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
            Settings.SaveFullscreen(ToggleFullscreen());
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
                    // Asked before the command runs, while there is still something to count.
                    var board = _host.Board;
                    bool any = board.Entries.Count + board.KeyboardEntries.Count > 0;
                    Staff(StaffCommandId.RemoveLastEntry);
                    _notice.Say(any ? Removed : NothingToRemove, RemovedSeconds);
                    break;
                case Key.K:
                    Staff(StaffCommandId.ToggleKeyboardMode);
                    // Without a recogniser keyboard mode is forced, which is not a choice to remember.
                    if (_host.VoiceAvailable && _host.View is { } view)
                    {
                        Settings.SaveKeyboardMode(!view.KeyboardMode);
                    }

                    break;
                case Key.Q:
                    if (Confirmed(ref _quitArmedAt))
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

    private bool Confirmed(ref double armedAt)
    {
        double now = Time.GetTicksMsec() / 1000.0;
        if (now - armedAt <= _host.Config.StaffConfirmSeconds)
        {
            armedAt = double.NegativeInfinity;
            return true;
        }

        armedAt = now;
        _notice.Say(QuitAgain, _host.Config.StaffConfirmSeconds);
        return false;
    }
}

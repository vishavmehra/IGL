using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Board;
using IGL.Game.Bridge;
using GodotInput = Godot.InputEvent;

namespace IGL.Game.Views;

/// <summary>
/// Sits above every screen: the staff key list, the voice-offline banner and the confirmation
/// that protects the board. Add it last so it draws on top.
/// </summary>
public sealed partial class StaffOverlay : Control, IGameView
{
    private IGameHost? _host;
    private Phase _phase = Phase.Attract;
    private bool _staffOpen;
    private double _confirmLeft;

    /// <summary>Set false if the app maps the staff keys itself and calls the methods instead.</summary>
    public bool HandlesKeys { get; set; } = true;

    public bool StaffOpen => _staffOpen;

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 100;
    }

    public void Bind(IGameHost host)
    {
        _host = host;
        QueueRedraw();
    }

    public void OnEvent(GameEvent e)
    {
        if (e is ResetCompleted)
        {
            _staffOpen = false;
            _confirmLeft = 0;
            QueueRedraw();
        }
    }

    public void Refresh(SessionView view)
    {
        _phase = view.Phase;
        QueueRedraw();
    }

    public void ToggleStaffScreen()
    {
        _staffOpen = !_staffOpen;
        QueueRedraw();
    }

    /// <summary>First call asks; a second one within the window clears today's board.</summary>
    public void RequestClear()
    {
        if (_host is null)
        {
            return;
        }

        if (_confirmLeft > 0)
        {
            _confirmLeft = 0;
            _host.Send(at => new StaffCommand(at, StaffCommandId.ClearBoard));
        }
        else
        {
            _confirmLeft = _host.Config.StaffConfirmSeconds;
        }

        QueueRedraw();
    }

    public override void _Input(GodotInput @event)
    {
        if (!HandlesKeys || @event is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: true, ShiftPressed: true } key)
        {
            return;
        }

        if (key.Keycode == Key.L)
        {
            RequestClear();
        }
        else if (key.Keycode == Key.M)
        {
            ToggleStaffScreen();
        }
        else if (key.Keycode == Key.S)
        {
            // The board window is its own viewport, so it never receives the main window's keys.
            GetParent().GetChildren().OfType<LeaderboardWindow>().FirstOrDefault()?.NextScreen();
        }
        else
        {
            return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        if (_confirmLeft > 0)
        {
            _confirmLeft -= delta;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_host is null)
        {
            return;
        }

        // Rounds have their own HUD along the top, so the banner stays off them.
        if (!_host.VoiceAvailable && _phase is Phase.Attract or Phase.Calibrate or Phase.Result)
        {
            ScreenKit.Panel(this, new Rect2(360, 0, 1200, 56), Palette.Navy, Palette.SignalRed, 4, 16);
            ScreenKit.Text(this, Strings.Get(Strings.UiKeyboardBanner), 960, 28, 34, Palette.CloudWhite, 1160);
        }

        if (_staffOpen)
        {
            PaintStaff();
        }

        if (_confirmLeft > 0)
        {
            PaintConfirm();
        }
    }

    private void PaintStaff()
    {
        DrawRect(new Rect2(0, 0, ScreenKit.Width, ScreenKit.Height), ScreenKit.Fade(Palette.Navy, 0.97f));
        ScreenKit.Brackets(this, new Rect2(260, 90, 1400, 900), Palette.Gold, 60, 6);

        // "STAFF — keys · keys" becomes a heading and one row per key.
        string[] head = Strings.Get(Strings.StaffTitle).Split(" \u2014 ", 2);
        ScreenKit.Text(this, head[0], 960, 180, 90, Palette.Gold, font: ScreenKit.Heavy);
        string[] rows = head.Length > 1 ? head[1].Split(" \u00B7 ") : System.Array.Empty<string>();
        if (!_host!.VoiceAvailable)
        {
            rows = WithoutDeadKeys(rows);
        }
        for (int i = 0; i < rows.Length; i++)
        {
            ScreenKit.Text(this, rows[i], 960, 290 + i * 66, 40, Palette.CloudWhite, 1300);
        }

        // Where the board and the session log are, for whoever has to copy them off the booth PC.
        ScreenKit.Text(this, ProjectSettings.GlobalizePath("user://"), 960, 975, 22, Palette.SkyBlue, 1300);

        if (_host!.StorageProblem is { } problem)
        {
            ScreenKit.Text(this, problem, 960, 860, 40, Palette.SignalRed, 1300);
        }

        if (!_host.VoiceAvailable)
        {
            ScreenKit.Text(this, Strings.Get(Strings.StaffMicMissing), 960, 930, 40, Palette.SignalRed, 1300);
        }
    }

    // STAFF_TITLE lists the finished game's keys. Without a microphone there is no mic test or mic
    // to cycle, keyboard mode cannot be turned off, and M only opens and closes this list.
    private static string[] WithoutDeadKeys(string[] rows) => rows
        .Where(r => !r.StartsWith("D ", System.StringComparison.Ordinal)
                    && !r.StartsWith("K ", System.StringComparison.Ordinal)
                    // With one monitor there is nothing to move or swap.
                    && (DisplayServer.GetScreenCount() > 1 || !r.StartsWith("S ", System.StringComparison.Ordinal)))
        .Select(r => r.StartsWith("M ", System.StringComparison.Ordinal) ? Strings.Get(Strings.StaffListKey) : r)
        .ToArray();

    private void PaintConfirm()
    {
        var box = new Rect2(260, 420, 1400, 240);
        ScreenKit.Panel(this, box, Palette.Navy, Palette.SignalRed, 8, 40);
        ScreenKit.Text(this, Strings.Get(Strings.StaffConfirmClear), 960, 520, 56, Palette.CloudWhite, 1320, ScreenKit.Heavy);
        ScreenKit.TimeBar(this, new Rect2(360, 600, 1200, 16), _confirmLeft / _host!.Config.StaffConfirmSeconds, Palette.SignalRed);
    }
}

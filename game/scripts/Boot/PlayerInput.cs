using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Speech;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Boot;

/// <summary>
/// The push-to-talk button, and keyboard mode: 1-9 zones in ZoneId order (Shift = two, Ctrl = three),
/// Q W E R T orders in OrderId order.
/// </summary>
public sealed partial class PlayerInput : Node
{
    /// <summary>The talk action, made once: a literal would make a native name on every call for the finalizer.</summary>
    public static readonly StringName Ptt = "ptt";

    private static readonly Key[] OrderKeys = { Key.Q, Key.W, Key.E, Key.R, Key.T };

    private CoreHost _host = null!;
    private ISpeechSource _speech = null!;
    private readonly HashSet<(bool Pad, int Device, long Code)> _down = new();
    private bool _held;
    private bool _recalibrated;

    public event Action<bool>? TalkingChanged;

    /// <summary>Whether the push-to-talk button is down, as far as the game knows.</summary>
    public bool Held => _held;

    public void Setup(CoreHost host, ISpeechSource speech)
    {
        _host = host;
        _speech = speech;
    }

    public override void _EnterTree() => Input.JoyConnectionChanged += OnJoyConnection;

    public override void _ExitTree() => Input.JoyConnectionChanged -= OnJoyConnection;

    // Releases are taken before the GUI sees them: a text box that gained focus while the button was
    // down would otherwise swallow the release.
    public override void _Input(Godot.InputEvent @event)
    {
        if (!@event.IsPressed() && @event.IsAction(Ptt) && Source(@event) is { } source)
        {
            _down.Remove(source);
            SetHeld(_down.Count > 0);
        }
    }

    // Presses are unhandled, so typing a space into a text box is not a button press.
    public override void _UnhandledInput(Godot.InputEvent @event)
    {
        if (!@event.IsPressed() || @event.IsEcho())
        {
            return;
        }

        if (@event.IsAction(Ptt) && Source(@event) is { } source)
        {
            _down.Add(source);
            SetHeld(true);
        }
        else if (@event is InputEventKey key && !(key.CtrlPressed && key.ShiftPressed)
                 && _host.View is { KeyboardMode: true } view && view.Phase != Phase.Initials)
        {
            SendKeyboardCall(key);
        }
    }

    // The release never arrives if the window loses focus while the button is down.
    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _down.Clear();
            SetHeld(false);
        }
    }

    // Nor if the gamepad or USB button is pulled out.
    private void OnJoyConnection(long device, bool connected)
    {
        if (!connected && _down.RemoveWhere(s => s.Pad && s.Device == device) > 0)
        {
            SetHeld(_down.Count > 0);
        }
    }

    // One entry per physical control, so letting go of one does not end a press still made by another.
    private static (bool Pad, int Device, long Code)? Source(Godot.InputEvent @event) => @event switch
    {
        InputEventKey key => (false, key.Device, (long)key.PhysicalKeycode),
        InputEventJoypadButton button => (true, button.Device, (long)button.ButtonIndex),
        _ => null,
    };

    private void SetHeld(bool held)
    {
        if (held == _held || (held && SpeechStartup.Blocks(_speech.Loading, _host.View?.KeyboardMode ?? false,
                _host.View is null or { Phase: Phase.Attract })))
        {
            return;
        }

        _held = held;
        if (held)
        {
            RestartCalibrationOnce();
        }

        _host.Send(at => held ? new ButtonPressed(at) : new ButtonReleased(at));
        _speech.SetTalking(held);
        TalkingChanged?.Invoke(held);
    }

    // Core restarts its calibration timer only once, so the measurement follows the same rule.
    private void RestartCalibrationOnce()
    {
        if (_host.View?.Phase != Phase.Calibrate)
        {
            _recalibrated = false;
        }
        else if (!_recalibrated)
        {
            _recalibrated = true;
            _speech.RestartCalibration();
        }
    }

    private void SendKeyboardCall(InputEventKey key)
    {
        // Physical codes: the layout of the booth laptop must not move the keys.
        int digit = (int)key.PhysicalKeycode - (int)Key.Key1;
        if (digit >= 0 && digit <= (int)ZoneId.VENT)
        {
            int? count = key.CtrlPressed ? 3 : key.ShiftPressed ? 2 : null;
            _host.Send(at => new KeyboardCall(at, (ZoneId)digit, count, null));
            return;
        }

        int order = Array.IndexOf(OrderKeys, key.PhysicalKeycode);
        if (order >= 0)
        {
            _host.Send(at => new KeyboardCall(at, null, null, (OrderId)order));
        }
    }
}

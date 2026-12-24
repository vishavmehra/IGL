using System;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Speech;

namespace IGL.Game.Boot;

/// <summary>
/// The push-to-talk button, and keyboard mode: 1-9 zones in ZoneId order (Shift = two, Ctrl = three),
/// Q W E R T orders in OrderId order.
/// </summary>
public sealed partial class PlayerInput : Node
{
    private static readonly Key[] OrderKeys = { Key.Q, Key.W, Key.E, Key.R, Key.T };

    private CoreHost _host = null!;
    private ISpeechSource _speech = null!;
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

    // Unhandled, so typing a space into a text box is not a button press.
    public override void _UnhandledKeyInput(Godot.InputEvent @event)
    {
        if (@event is not InputEventKey { Echo: false } key)
        {
            return;
        }

        if (key.IsAction("ptt"))
        {
            SetHeld(key.Pressed);
        }
        else if (key.Pressed && !(key.CtrlPressed && key.ShiftPressed)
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
            SetHeld(false);
        }
    }

    private void SetHeld(bool held)
    {
        if (held == _held)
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

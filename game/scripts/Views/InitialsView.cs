using System;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Boot;
using IGL.Game.Bridge;
using GodotInput = Godot.InputEvent;

namespace IGL.Game.Views;

/// <summary>
/// Arcade-style initials. Button: hold to run through the letters, tap to keep one and move on (the
/// tap on the third saves). Up/Down change, letters and digits type directly, Enter saves, Esc skips.
/// Gamepad: D-pad or left stick change and move, Start saves, Back skips, the talk buttons act as the button.
/// </summary>
public sealed partial class InitialsView : ScreenView
{
    // Core drops the letters when its timer ends, so hand them over a few ticks before.
    private const double AutoSubmitSeconds = 0.1;

    // Stops the press that left the previous screen from also confirming the first letter.
    private const double ArmSeconds = 0.4;

    // A stick must be pushed well over to act, and nearly released before it acts again.
    private const float StickOn = 0.6f;
    private const float StickOff = 0.3f;

    private bool _stickHeld;
    private double _movedAt;
    private InitialsEntry _entry = new(0);
    private bool _sent;

    /// <summary>What is entered so far; the automatic player reads it to know when to let go.</summary>
    public InitialsEntry Entry => _entry;

    protected override bool Owns(Phase phase) => phase == Phase.Initials;

    protected override void Entered()
    {
        _entry = new InitialsEntry(Host!.Config.InitialsLength);
        _sent = false;
        _movedAt = 0;
    }

    protected override void Refreshed(SessionView view)
    {
        if (!_sent && view.PhaseTimeLeft is { } left && left <= AutoSubmitSeconds)
        {
            Submit(_entry.Text);
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (!Visible || _sent)
        {
            return;
        }

        // Releases arrive as events before this; a button that is up without one was lost with the focus.
        if (!Input.IsActionPressed(PlayerInput.Ptt))
        {
            _entry.Cancel();
        }
        else if (_entry.Tick(delta))
        {
            Moved();
        }
    }

    public override void _Input(GodotInput @event)
    {
        if (!Visible || _sent || Shown < ArmSeconds)
        {
            return;
        }

        if (@event is InputEventJoypadMotion motion)
        {
            Stick(motion);
            return;
        }

        if (@event.IsActionReleased(PlayerInput.Ptt))
        {
            if (_entry.Up())
            {
                Submit(_entry.Text);
            }

            Moved();
            return;
        }

        if (!@event.IsPressed() || @event is InputEventWithModifiers { CtrlPressed: true })
        {
            return;
        }

        if (@event is InputEventJoypadButton button && !@event.IsActionPressed(PlayerInput.Ptt))
        {
            Pad(button.ButtonIndex);
            return;
        }

        var key = @event as InputEventKey;
        if (@event.IsActionPressed(PlayerInput.Ptt))
        {
            _entry.Down();
        }
        else if (key is null)
        {
            return;
        }
        else if (key.Keycode == Key.Up)
        {
            _entry.Step(1);
        }
        else if (key.Keycode == Key.Down)
        {
            _entry.Step(-1);
        }
        else if (key.Keycode == Key.Left || key.Keycode == Key.Backspace)
        {
            _entry.Back(key.Keycode == Key.Backspace);
        }
        else if (key.Keycode == Key.Right)
        {
            _entry.Forward();
        }
        else if (key.Keycode is Key.Enter or Key.KpEnter)
        {
            _entry.Confirm();
            Submit(_entry.Text);
        }
        else if (key.Keycode == Key.Escape)
        {
            Submit("");
        }
        else if (key.Echo || !_entry.Type((char)key.Unicode))
        {
            return;
        }

        Moved();
    }

    // VERIFY IN GODOT: D-pad and Start/Back button indices and left stick axes on the booth pad.
    private void Pad(JoyButton button)
    {
        switch (button)
        {
            case JoyButton.DpadUp:
                _entry.Step(1);
                break;
            case JoyButton.DpadDown:
                _entry.Step(-1);
                break;
            case JoyButton.DpadLeft:
                _entry.Back(false);
                break;
            case JoyButton.DpadRight:
                _entry.Forward();
                break;
            case JoyButton.Start:
                _entry.Confirm();
                Submit(_entry.Text);
                break;
            case JoyButton.Back:
                Submit("");
                break;
            default:
                return;
        }

        Moved();
    }

    private void Stick(InputEventJoypadMotion motion)
    {
        if (motion.Axis is not (JoyAxis.LeftX or JoyAxis.LeftY))
        {
            return;
        }

        float value = motion.AxisValue;
        if (_stickHeld)
        {
            _stickHeld = Mathf.Abs(value) > StickOff;
            return;
        }

        if (Mathf.Abs(value) < StickOn)
        {
            return;
        }

        _stickHeld = true;
        if (motion.Axis == JoyAxis.LeftY)
        {
            Pad(value < 0 ? JoyButton.DpadUp : JoyButton.DpadDown);
        }
        else
        {
            Pad(value < 0 ? JoyButton.DpadLeft : JoyButton.DpadRight);
        }
    }

    private void Moved()
    {
        _movedAt = Shown;
        QueueRedraw();
    }

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        const float x = ScreenKit.Margin;
        ScreenKit.Over(this, Strings.Get(Strings.UiInitialsPrompt), x, 150, 128, Palette.CloudWhite, 1300, ScreenKit.Heavy);
        if (view.Result is { } result)
        {
            ScreenKit.Over(this, Math.Max(0, result.Total).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
                + "  \u00B7  " + result.Title, x, 262, 64, Palette.Gold, 1300, ScreenKit.Heavy);
        }

        for (int i = 0; i < _entry.Length; i++)
        {
            Tile(i);
        }

        // The button first: it is all a booth player has. Keys below it, then the pad.
        Glyphs.KeyLine(this, Strings.Get(view.KeyboardMode ? Strings.UiInitialsHelpSaveKeys : Strings.UiInitialsHelpSave),
            x, 918, ScreenKit.Body, Palette.CloudWhite);
        Glyphs.KeyLine(this, Strings.Get(Strings.UiInitialsHelp), x, 970, ScreenKit.Small, Palette.CloudWhite);

        if (Input.GetConnectedJoypads().Count > 0)
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiInitialsHelpPad), x, 1020, ScreenKit.Small, Palette.Dim, 1100);
        }

        double total = host.Config.InitialsTimeoutSeconds;
        double left = view.PhaseTimeLeft ?? total;
        ScreenKit.Figures(this, ((int)Math.Ceiling(left)).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ScreenKit.Width - x, 520, 300, Palette.CloudWhite, HorizontalAlignment.Right);
        ScreenKit.Over(this, Strings.Get(Strings.UiInitialsHelpWait), ScreenKit.Width - x, 700, ScreenKit.Body, Palette.SkyBlue, 600, align: HorizontalAlignment.Right);
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), left / total, Palette.SkyBlue);
    }

    private void Tile(int i)
    {
        bool active = i == _entry.Cursor;
        float t = Motion.At(Shown - _movedAt, 0, 0.25);
        var box = new Rect2(ScreenKit.Margin + (i * 372), 390, 340, 430);
        if (active)
        {
            box.Position += new Vector2(0, -18 * (Motion.Reduced ? 1 : Motion.Land(t)));
            ScreenKit.Glow(this, box.GetCenter(), new Vector2(640, 720), ScreenKit.Fade(Palette.Gold, 0.28f));
        }

        ScreenKit.Surface(this, box, active ? 0.97f : 0.7f, 30);
        char letter = _entry[i] != '\0' ? _entry[i] : active && !_entry.Typing ? InitialsEntry.Alphabet[0] : ' ';
        var centre = box.GetCenter();
        ScreenKit.Text(this, letter.ToString(), centre.X, centre.Y, 340, active ? Palette.Gold : Palette.CloudWhite, 280, ScreenKit.Heavy);
        if (letter == ' ')
        {
            DrawRect(new Rect2(centre.X - 70, box.End.Y - 70, 140, 12), ScreenKit.Fade(Palette.CloudWhite, active ? 0.8f : 0.3f));
        }

        if (!active)
        {
            return;
        }

        DrawRect(new Rect2(box.Position.X + 60, box.End.Y - 14, box.Size.X - 120, 8), Palette.Gold);
        Icons.Chevron(this, new Vector2(centre.X, box.Position.Y - 34), 40, -1, Palette.Gold);
        Icons.Chevron(this, new Vector2(centre.X, box.End.Y + 38), 40, 1, Palette.Gold);
    }

    private void Submit(string initials)
    {
        _sent = true;
        Host!.Send(at => new InitialsSubmitted(at, initials));
    }
}

using System;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;
using GodotInput = Godot.InputEvent;

namespace IGL.Game.Views;

/// <summary>
/// Arcade-style initials. Button: keep this letter and move on (the third one saves).
/// Up/Down change, letters and digits type directly, Enter saves, Esc skips.
/// Gamepad: D-pad or left stick change and move, Start saves, Back skips, the talk buttons confirm a letter.
/// </summary>
public sealed partial class InitialsView : ScreenView
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    // Core drops the letters when its timer ends, so hand them over a few ticks before.
    private const double AutoSubmitSeconds = 0.1;

    // Stops the press that left the previous screen from also confirming the first letter.
    private const double ArmSeconds = 0.4;

    // Strings has no gamepad wording yet; shown only when a pad is plugged in.
    private const string PadHelp = "Pad: D-pad or stick to change · Start saves · Back skips";

    // A stick must be pushed well over to act, and nearly released before it acts again.
    private const float StickOn = 0.6f;
    private const float StickOff = 0.3f;

    private bool _stickHeld;
    private double _movedAt;
    private char[] _letters = Array.Empty<char>();
    private int _cursor;
    private bool _typing;
    private bool _sent;

    protected override bool Owns(Phase phase) => phase == Phase.Initials;

    protected override void Entered()
    {
        _letters = new char[Host!.Config.InitialsLength];
        _cursor = 0;
        _typing = false;
        _sent = false;
        _movedAt = 0;
    }

    protected override void Refreshed(SessionView view)
    {
        if (!_sent && view.PhaseTimeLeft is { } left && left <= AutoSubmitSeconds)
        {
            Submit(Entry());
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

        if (!@event.IsPressed() || @event is InputEventWithModifiers { CtrlPressed: true })
        {
            return;
        }

        if (@event is InputEventJoypadButton button && !@event.IsActionPressed("ptt"))
        {
            Pad(button.ButtonIndex);
            return;
        }

        var key = @event as InputEventKey;
        if (@event.IsActionPressed("ptt"))
        {
            Next();
        }
        else if (key is null)
        {
            return;
        }
        else if (key.Keycode == Key.Up)
        {
            Step(1);
        }
        else if (key.Keycode == Key.Down)
        {
            Step(-1);
        }
        else if (key.Keycode == Key.Left || key.Keycode == Key.Backspace)
        {
            Back(key.Keycode == Key.Backspace);
        }
        else if (key.Keycode == Key.Right)
        {
            Forward();
        }
        else if (key.Keycode is Key.Enter or Key.KpEnter)
        {
            if (!_typing)
            {
                Keep();
            }

            Submit(Entry());
        }
        else if (key.Keycode == Key.Escape)
        {
            Submit("");
        }
        else if (!key.Echo && Alphabet.IndexOf(char.ToUpperInvariant((char)key.Unicode)) >= 0)
        {
            _letters[_cursor] = char.ToUpperInvariant((char)key.Unicode);
            _cursor = Math.Min(_cursor + 1, _letters.Length - 1);
            _typing = true;
        }
        else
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
                Step(1);
                break;
            case JoyButton.DpadDown:
                Step(-1);
                break;
            case JoyButton.DpadLeft:
                Back(false);
                break;
            case JoyButton.DpadRight:
                Forward();
                break;
            case JoyButton.Start:
                if (!_typing)
                {
                    Keep();
                }

                Submit(Entry());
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

    private void Forward()
    {
        if (_cursor < _letters.Length - 1)
        {
            Keep();
            _cursor++;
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

        for (int i = 0; i < _letters.Length; i++)
        {
            Tile(i);
        }

        // Help sits in one column beside the letters, keys drawn as keys.
        const float help = 1290;
        ScreenKit.Surface(this, new Rect2(help - 36, 392, 630, 330), 0.88f, 26);
        float y = 446;
        foreach (string part in (Strings.Get(Strings.UiInitialsHelp) + " \u00B7 "
            + Strings.Get(view.KeyboardMode ? Strings.UiInitialsHelpSaveKeys : Strings.UiInitialsHelpSave)).Split(" \u00B7 "))
        {
            // One instruction per row; a row that names a key shows the key.
            Glyphs.KeyLine(this, part, help, y, ScreenKit.Body, Palette.CloudWhite);
            y += 62;
        }

        if (Input.GetConnectedJoypads().Count > 0)
        {
            ScreenKit.Over(this, PadHelp, x, 910, ScreenKit.Body, Palette.CloudWhite, 1100);
        }

        double total = host.Config.InitialsTimeoutSeconds;
        double left = view.PhaseTimeLeft ?? total;
        ScreenKit.Over(this, Strings.Get(Strings.UiInitialsHelpWait), x, 968, ScreenKit.Body, Palette.SkyBlue, 1100);
        ScreenKit.Over(this, ((int)Math.Ceiling(left)).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ScreenKit.Width - x, 960, 128, Palette.CloudWhite, 200, ScreenKit.Heavy, HorizontalAlignment.Right);
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), left / total, Palette.SkyBlue);
    }

    private void Tile(int i)
    {
        bool active = i == _cursor;
        float t = Motion.At(Shown - _movedAt, 0, 0.25);
        var box = new Rect2(ScreenKit.Margin + (i * 344), 404, 312, 400);
        if (active)
        {
            box.Position += new Vector2(0, -18 * (Motion.Reduced ? 1 : Motion.Land(t)));
            ScreenKit.Glow(this, box.GetCenter(), new Vector2(640, 720), ScreenKit.Fade(Palette.Gold, 0.28f));
        }

        ScreenKit.Surface(this, box, active ? 0.97f : 0.7f, 30);
        char letter = _letters[i] != '\0' ? _letters[i] : active && !_typing ? Alphabet[0] : ' ';
        var centre = box.GetCenter();
        ScreenKit.Text(this, letter.ToString(), centre.X, centre.Y, 300, active ? Palette.Gold : Palette.CloudWhite, 280, ScreenKit.Heavy);
        if (_letters[i] == '\0' && letter == ' ')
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

    private void Keep()
    {
        if (_letters[_cursor] == '\0')
        {
            _letters[_cursor] = Alphabet[0];
        }
    }

    private void Next()
    {
        // After typing, an empty slot means "that's all"; the button must not add a stray A.
        if (_typing && _letters[_cursor] == '\0')
        {
            Submit(Entry());
            return;
        }

        bool last = _cursor == _letters.Length - 1;
        Keep();
        if (last)
        {
            Submit(Entry());
        }
        else
        {
            _cursor++;
        }
    }

    private void Step(int direction)
    {
        int index = _letters[_cursor] == '\0' ? 0 : Alphabet.IndexOf(_letters[_cursor]);
        _letters[_cursor] = Alphabet[(index + direction + Alphabet.Length) % Alphabet.Length];
        _typing = false;
    }

    private void Back(bool erase)
    {
        if (erase && _letters[_cursor] != '\0')
        {
            _letters[_cursor] = '\0';
            return;
        }

        _cursor = Math.Max(0, _cursor - 1);
        if (erase)
        {
            _letters[_cursor] = '\0';
        }
    }

    private string Entry() => new string(_letters).Replace("\0", "", StringComparison.Ordinal);

    private void Submit(string initials)
    {
        _sent = true;
        Host!.Send(at => new InitialsSubmitted(at, initials));
    }
}

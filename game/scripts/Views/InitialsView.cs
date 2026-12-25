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
/// </summary>
public sealed partial class InitialsView : ScreenView
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    // Core drops the letters when its timer ends, so hand them over a few ticks before.
    private const double AutoSubmitSeconds = 0.1;

    // Stops the press that left the previous screen from also confirming the first letter.
    private const double ArmSeconds = 0.4;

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
        if (!Visible || _sent || Shown < ArmSeconds || !@event.IsPressed()
            || @event is InputEventWithModifiers { CtrlPressed: true })
        {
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
            if (_cursor < _letters.Length - 1)
            {
                Keep();
                _cursor++;
            }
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

        QueueRedraw();
    }

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        ScreenKit.Text(this, Strings.Get(Strings.UiInitialsPrompt), 960, 160, 100, Palette.CloudWhite, font: ScreenKit.Heavy);
        if (view.Result is { } result)
        {
            ScreenKit.Text(this, Math.Max(0, result.Total).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
                + "  \u2014  " + result.Title, 960, 290, 56, Palette.Gold);
        }

        for (int i = 0; i < _letters.Length; i++)
        {
            float x = 960 + (i - (_letters.Length - 1) / 2f) * 280;
            bool active = i == _cursor;
            Color edge = active ? Palette.Gold : Palette.ZoneOutline;
            ScreenKit.Panel(this, new Rect2(x - 115, 445, 230, 290), ScreenKit.Fade(Palette.ZoneOutline, active ? 0.9f : 0.5f), edge, active ? 8 : 3, 32);
            char letter = _letters[i] != '\0' ? _letters[i] : active && !_typing ? Alphabet[0] : '_';
            ScreenKit.Text(this, letter.ToString(), x, 590, 180, Palette.CloudWhite, 200, ScreenKit.Heavy);
            if (active)
            {
                Icons.Chevron(this, new Vector2(x, 405), 36, -1, Palette.Gold);
                Icons.Chevron(this, new Vector2(x, 775), 36, 1, Palette.Gold);
            }
        }

        ScreenKit.Text(this, Strings.Get(Strings.UiInitialsHelp), 960, 838, 40, Palette.CloudWhite);
        ScreenKit.Text(this, Strings.Get(view.KeyboardMode ? Strings.UiInitialsHelpSaveKeys : Strings.UiInitialsHelpSave),
            960, 890, 40, Palette.CloudWhite);
        ScreenKit.Text(this, Strings.Get(Strings.UiInitialsHelpWait), 960, 936, 36, Palette.SkyBlue);
        double total = host.Config.InitialsTimeoutSeconds;
        double left = view.PhaseTimeLeft ?? total;
        ScreenKit.TimeBar(this, new Rect2(410, 965, 1100, 16), left / total, Palette.SkyBlue);
        ScreenKit.Text(this, ((int)Math.Ceiling(left)).ToString(System.Globalization.CultureInfo.InvariantCulture),
            1570, 973, 40, Palette.CloudWhite);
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

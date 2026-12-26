using System;

namespace IGL.Game.Views;

/// <summary>
/// The letters being entered, and what the one talk button does with them. Hold it: the current letter
/// runs A to Z and stays where it is let go. Tap it: keep the letter and move on. No engine types, so
/// it can be tested.
/// </summary>
public sealed class InitialsEntry
{
    public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    // The button cycles letters only; digits are reached with the keys.
    private const int Cycled = 26;

    // Shorter than this is a tap.
    public const double HoldSeconds = 0.35;

    // Core ends this screen after InitialsTimeoutSeconds whatever is pressed, so the pace has to fit:
    // the first few steps are slow enough to stop on A to E, the rest quicker, and "WMV" still fits.
    public const double SlowStep = 0.4;
    public const double FastStep = 0.25;
    private const int SlowSteps = 3;

    private readonly char[] _letters;
    private bool _down;
    private double _wait;
    private int _steps;

    public InitialsEntry(int length) => _letters = new char[length];

    public int Length => _letters.Length;

    public int Cursor { get; private set; }

    /// <summary>True after a key typed a letter; empty slots then stay blank instead of showing A.</summary>
    public bool Typing { get; private set; }

    public string Text => new string(_letters).Replace("\0", "", StringComparison.Ordinal);

    /// <summary>The letter in a slot, '\0' when empty.</summary>
    public char this[int slot] => _letters[slot];

    public void Down()
    {
        _down = true;
        _wait = HoldSeconds;
        _steps = 0;
    }

    /// <summary>Time passing with the button down; true when the letter changed.</summary>
    public bool Tick(double delta)
    {
        if (!_down)
        {
            return false;
        }

        _wait -= delta;
        if (_wait > 0)
        {
            return false;
        }

        // One step a frame at most: a stalled frame must not jump letters nobody saw.
        _steps++;
        _wait = _steps <= SlowSteps ? SlowStep : FastStep;

        // An empty slot shows A (unless typing left it blank), so the first step moves on from there.
        int now = _letters[Cursor] != '\0' ? Alphabet.IndexOf(_letters[Cursor]) : Typing ? -1 : 0;
        _letters[Cursor] = Alphabet[now + 1 >= Cycled ? 0 : now + 1];
        Typing = false;
        return true;
    }

    /// <summary>The button let go. True when this was the tap that finishes: save now.</summary>
    public bool Up()
    {
        // A release with no press here belongs to the screen before.
        if (!_down)
        {
            return false;
        }

        _down = false;
        return _steps == 0 && Accept();
    }

    /// <summary>Forget a press whose release never came (focus lost, button unplugged).</summary>
    public void Cancel() => _down = false;

    public void Step(int direction)
    {
        int index = _letters[Cursor] == '\0' ? 0 : Alphabet.IndexOf(_letters[Cursor]);
        _letters[Cursor] = Alphabet[(index + direction + Alphabet.Length) % Alphabet.Length];
        Typing = false;
    }

    /// <summary>A typed letter or digit; anything else is ignored and returns false.</summary>
    public bool Type(char ch)
    {
        ch = char.ToUpperInvariant(ch);
        if (Alphabet.IndexOf(ch) < 0)
        {
            return false;
        }

        _letters[Cursor] = ch;
        Cursor = Math.Min(Cursor + 1, Length - 1);
        Typing = true;
        return true;
    }

    public void Forward()
    {
        if (Cursor < Length - 1)
        {
            Keep();
            Cursor++;
        }
    }

    public void Back(bool erase)
    {
        if (erase && _letters[Cursor] != '\0')
        {
            _letters[Cursor] = '\0';
            return;
        }

        Cursor = Math.Max(0, Cursor - 1);
        if (erase)
        {
            _letters[Cursor] = '\0';
        }
    }

    /// <summary>Enter or Start: what is on the tile counts, unless typing left it blank.</summary>
    public void Confirm()
    {
        if (!Typing)
        {
            Keep();
        }
    }

    private void Keep()
    {
        if (_letters[Cursor] == '\0')
        {
            _letters[Cursor] = Alphabet[0];
        }
    }

    private bool Accept()
    {
        // After typing, an empty slot means "that's all"; the button must not add a stray A.
        if (Typing && _letters[Cursor] == '\0')
        {
            return true;
        }

        bool last = Cursor == Length - 1;
        Keep();
        if (!last)
        {
            Cursor++;
        }

        return last;
    }
}

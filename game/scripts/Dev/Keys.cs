#if DEBUG
using System;
using System.Collections.Generic;
using Godot;

namespace IGL.Game.Dev;

/// <summary>Real key events through Godot's input pipeline, released a few ticks after the press.</summary>
public sealed class Keys
{
    private readonly List<(Key Key, int TicksLeft)> _down = new();

    public void Tap(Key key, bool shift = false, bool ctrl = false, int ticks = 3)
    {
        Send(key, true, shift, ctrl);
        _down.Add((key, ticks));
    }

    public void Hold(Key key) => Send(key, true, false, false);

    public void Release(Key key) => Send(key, false, false, false);

    public void Tick()
    {
        for (var i = _down.Count - 1; i >= 0; i--)
        {
            var (key, left) = _down[i];
            if (left > 0)
            {
                _down[i] = (key, left - 1);
                continue;
            }

            Release(key);
            _down.RemoveAt(i);
        }
    }

    private static void Send(Key key, bool pressed, bool shift, bool ctrl)
    {
        long code = (long)key;
        Input.ParseInputEvent(new InputEventKey
        {
            Keycode = key,
            PhysicalKeycode = key,
            Unicode = code is >= 32 and < 127 ? Char.ToLowerInvariant((char)code) : 0,
            Pressed = pressed,
            ShiftPressed = shift,
            CtrlPressed = ctrl,
        });
    }
}
#endif

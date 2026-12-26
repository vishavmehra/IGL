using Godot;
using IGL.Core.Config;
using IGL.Core.Squad;

namespace IGL.Game.Views;

/// <summary>
/// The voice strip, the signature of the interface: a calm line at rest, a gold waveform while the
/// button is held, then the words that were recognised, set large with their verdict.
/// </summary>
public partial class HudView
{
    private const float StripLeft = 650;
    private const float StripWidth = 640;
    private const float StripWideMost = 700; // never meets the squad or the hints
    private const float StripBottom = 1046;
    private const float KeysLeft = 718;

    private static readonly string[] KeyHelp =
    {
        Strings.UiKeysZones, Strings.UiKeysCounts, Strings.UiKeysOrders1, Strings.UiKeysOrders2,
    };

    private readonly Vector2[] _tick = new Vector2[3];

    // One line of feedback at a time, always in the same calm place: what was heard, else who obeyed,
    // else the waveform. In keyboard mode it takes the key help's place for that moment.
    private void DrawVoice()
    {
        // In voice mode every replayed word is the player's own, so it keeps the microphone beside it.
        if (Replaying && !_keyboard && (VoicePlaying || (_heardLeft > 0 && !_unrecognised)))
        {
            DrawOwnVoice();
            return;
        }

        bool heard = _heardLeft > 0 && !_talking;
        bool order = !heard && _orderLeft > 0 && !_talking;
        if (_keyboard)
        {
            // The mode stays named above the strip too: a keyboard round is never taken for a voice one.
            ScreenKit.Over(this, Strings.Get(Strings.UiBoardKeyboard), KeysLeft, 850, ScreenKit.Small, Palette.Gold);
            if (!heard && !order)
            {
                DrawKeys();
                return;
            }
        }

        DrawStrip(heard, order);
    }

    // Keys straight on the shade, in one left-aligned column: no box.
    private void DrawKeys()
    {
        for (var i = 0; i < KeyHelp.Length; i++)
        {
            Glyphs.KeyLine(this, Strings.Get(KeyHelp[i]), KeysLeft, 898 + (i * 48), ScreenKit.Small, Palette.CloudWhite);
        }
    }

    private void DrawStrip(bool heard, bool order)
    {
        // The strip swells when it wakes: the button is felt even from the back of the queue.
        float t = Motion.Out(Motion.At(_time - _talkAt, 0, 0.25));
        float grow = Motion.Reduced ? (_talking ? 1 : 0) : _talking ? t : 1 - t;
        float badge = heard && _mark != Mark.None ? 92 : 0;
        float height = heard || order ? 124 : 84 + (40 * grow);
        float width = StripWidth;
        int size = 0;
        float text = 0;
        float lead = 0;
        if (heard)
        {
            size = ScreenKit.FitSize(ScreenKit.Heavy, _heard, 96, StripWideMost - badge - 80);
            text = ScreenKit.Measure(ScreenKit.Heavy, _heard, size);
            width = Mathf.Max(StripWidth, text + badge + 96);
        }
        else if (order)
        {
            lead = _orderBot is null ? 0 : 84;
            size = ScreenKit.FitSize(ScreenKit.Heavy, _order, 72, StripWideMost - lead - 80);
            text = ScreenKit.Measure(ScreenKit.Heavy, _order, size);
        }

        var strip = new Rect2(960 - (width / 2), StripBottom - height, width, height);
        if (grow > 0)
        {
            ScreenKit.Glow(this, strip.GetCenter(), new Vector2(width * 1.5f, height * 2.8f), ScreenKit.Fade(Palette.Gold, 0.3f * grow));
        }

        ScreenKit.Surface(this, strip, 0.95f, height / 2);
        float mid = strip.GetCenter().Y;
        if (heard)
        {
            float rise = Motion.Rise(Motion.At(_time - _heardAt, 0, 0.25), 16);
            float left = 960 - ((text + badge) / 2);
            ScreenKit.Over(this, _heard, left, mid + rise, size, _unrecognised ? Palette.Dim : Palette.CloudWhite, font: ScreenKit.Heavy);
            DrawBadge(new Vector2(left + text + 56, mid + rise));
            return;
        }

        if (order)
        {
            float rise = Motion.Rise(Motion.At(_time - _orderAt, 0, 0.25), 16);
            float left = 960 - ((text + lead) / 2);
            if (_orderBot is { } bot)
            {
                Glyphs.Emblem(this, bot, new Vector2(left + 32, mid + rise), 36);
            }

            ScreenKit.Over(this, _order, left + lead, mid + rise, size, _orderOnTime ? Palette.SkyBlue : Palette.Gold, font: ScreenKit.Heavy);
            return;
        }

        var button = new Vector2(strip.Position.X + (height / 2), mid);
        DrawCircle(button, 32 + (8 * grow), _talking ? Palette.Gold : Palette.ZoneOutline);
        Microphone(button, _talking ? Palette.Navy : Palette.CloudWhite);

        float from = strip.Position.X + height + 12;
        float step = (strip.End.X - 48 - from) / WaveBars;
        for (var i = 0; i < WaveBars; i++)
        {
            // A living floor shows it is listening even in a pause; at rest a slow breath says it is there.
            float level = _talking ? _wave[i] : 0;
            float idle = _talking ? 6 + (5 * Mathf.Sin((float)(_time * 9) + (i * 0.7f)))
                : Motion.Reduced ? 0 : 6 + (9 * Mathf.Pow(Mathf.Max(0, Mathf.Sin((float)(_time * 1.8) - (i * 0.16f))), 6));
            float h = Mathf.Max(6, idle + (level * (height - 40)));
            var colour = _talking ? ScreenKit.Fade(Palette.Gold, 0.45f + (0.55f * i / WaveBars)) : ScreenKit.Fade(Palette.CloudWhite, 0.3f);
            DrawRect(new Rect2(from + (i * step), mid - (h / 2), step - 3.5f, h), colour);
        }
    }

    // Spoken after the hit: shown so the player knows the mic worked, but small, dim and with no tick,
    // above the round result and never in its place.
    private void DrawTooLate()
    {
        int size = ScreenKit.FitSize(ScreenKit.Heavy, _heard, 48, 540);
        float width = ScreenKit.Measure(ScreenKit.Heavy, _heard, size) + 72;
        var strip = new Rect2(ScreenKit.Width - ScreenKit.Edge - width, 820, width, 76);
        ScreenKit.Surface(this, strip, 0.9f, 38);
        ScreenKit.Over(this, _heard, strip.Position.X + 36, strip.GetCenter().Y, size, Palette.Dim, font: ScreenKit.Heavy);
    }

    // In the replay: a lit microphone says "this is your voice"; the bars move while it is heard.
    private void DrawOwnVoice()
    {
        bool words = _heardLeft > 0 && !_unrecognised;
        int size = words ? ScreenKit.FitSize(ScreenKit.Heavy, _heard, 84, StripWideMost - 200) : 0;
        float text = words ? ScreenKit.Measure(ScreenKit.Heavy, _heard, size) : 0;
        float width = Mathf.Max(StripWidth, text + 320);
        var strip = new Rect2(960 - (width / 2), StripBottom - 124, width, 124);
        ScreenKit.Surface(this, strip, 0.95f, 62);
        float mid = strip.GetCenter().Y;
        var button = new Vector2(strip.Position.X + 62, mid);
        DrawCircle(button, 40, Palette.Gold);
        Microphone(button, Palette.Navy);

        // Six bars while there are words to read, the whole strip while there are none.
        int bars = words ? 6 : WaveBars;
        float step = words ? 11 : (width - 200) / WaveBars;
        float from = strip.Position.X + 122;
        for (var i = 0; i < bars; i++)
        {
            float phase = Motion.Reduced || !VoicePlaying ? i + 1 : (float)(_time * 9) + i;
            float h = 12 + (42 * Mathf.Abs(Mathf.Sin(phase * 0.9f) * Mathf.Sin((phase * 0.37f) + 1)));
            DrawRect(new Rect2(from + (i * step), mid - (h / 2), step - 3.5f, h), Palette.Gold);
        }

        if (words)
        {
            float left = from + (bars * step) + 24;
            ScreenKit.Over(this, _heard, left, mid, size, Palette.CloudWhite, font: ScreenKit.Heavy);
            DrawBadge(new Vector2(left + text + 56, mid));
        }
    }

    private void Microphone(Vector2 at, Color colour)
    {
        DrawLine(at + new Vector2(0, -14), at + new Vector2(0, -1), colour, 14);
        DrawCircle(at + new Vector2(0, -14), 7, colour);
        DrawCircle(at + new Vector2(0, -1), 7, colour);
        DrawArc(at + new Vector2(0, -2), 14, 0, Mathf.Pi, 20, colour, 3.5f, true);
        DrawLine(at + new Vector2(0, 12), at + new Vector2(0, 20), colour, 3.5f);
    }

    private void DrawBadge(Vector2 at)
    {
        if (_mark == Mark.None)
        {
            return;
        }

        var tint = _mark switch
        {
            Mark.Good => Palette.Mint,
            Mark.Close => Palette.Gold,
            _ => Palette.SignalRed,
        };
        // A filled badge with a drawn shape: tick, wave ("about") or cross.
        DrawCircle(at, 40, tint);
        var ink = Palette.Navy;
        if (_mark == Mark.Bad)
        {
            DrawLine(at + new Vector2(-15, -15), at + new Vector2(15, 15), ink, 9, true);
            DrawLine(at + new Vector2(-15, 15), at + new Vector2(15, -15), ink, 9, true);
        }
        else if (_mark == Mark.Close)
        {
            for (var row = -1; row <= 1; row += 2)
            {
                for (var i = 0; i < 4; i++)
                {
                    DrawLine(at + new Vector2(-20 + (i * 10), (row * 8) + (i % 2 == 0 ? 3 : -3)),
                        at + new Vector2(-10 + (i * 10), (row * 8) + (i % 2 == 0 ? -3 : 3)), ink, 6, true);
                }
            }
        }
        else
        {
            _tick[0] = at + new Vector2(-18, 1);
            _tick[1] = at + new Vector2(-6, 14);
            _tick[2] = at + new Vector2(19, -14);
            DrawPolyline(_tick, ink, 10, true);
        }
    }
}

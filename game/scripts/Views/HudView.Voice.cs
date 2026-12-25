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
    private const float StripLeft = 640;
    private const float StripWidth = 640;
    private const float StripBottom = 1046;

    private static readonly string[] KeyHelp =
    {
        Strings.UiKeysZones, Strings.UiKeysCounts, Strings.UiKeysOrders1, Strings.UiKeysOrders2,
    };

    private readonly Vector2[] _tick = new Vector2[3];

    private void DrawVoice()
    {
        float top = _keyboard ? DrawKeyStrip() : DrawWaveStrip();
        DrawOrder(_keyboard && _heardLeft > 0 ? top - 148 : top - 40);
        if (_heardLeft <= 0)
        {
            return;
        }

        // In voice mode the words take the waveform's place; over the keys they stand above them.
        if (_keyboard)
        {
            DrawHeard(top - 62, surface: true);
        }
        else if (!_talking)
        {
            DrawHeard(984, surface: false);
        }
    }

    private float DrawKeyStrip()
    {
        var strip = new Rect2(StripLeft, 836, StripWidth, StripBottom - 836);
        ScreenKit.Surface(this, strip, 0.94f, 24);
        ScreenKit.Text(this, Strings.Get(Strings.UiBoardKeyboard), 960, 862, ScreenKit.Small, Palette.Gold, StripWidth - 40);
        for (var i = 0; i < KeyHelp.Length; i++)
        {
            string line = Strings.Get(KeyHelp[i]);
            float width = Glyphs.KeyLine(this, line, 0, 0, ScreenKit.Small, Palette.CloudWhite, draw: false);
            Glyphs.KeyLine(this, line, 960 - (width / 2), 904 + (i * 40), ScreenKit.Small, Palette.CloudWhite);
        }

        return strip.Position.Y;
    }

    private float DrawWaveStrip()
    {
        // The strip swells when it wakes: the button is felt even from the back of the queue.
        float awake = _talking || _heardLeft > 0 ? 1 : 0;
        float t = Motion.Out(Motion.At(_time - (_talking ? _talkAt : _heardLeft > 0 ? _heardAt : _talkAt), 0, 0.25));
        float grow = Motion.Reduced ? awake : awake > 0 ? t : 1 - t;
        float height = 92 + (36 * grow);
        var strip = new Rect2(StripLeft, StripBottom - height, StripWidth, height);
        if (_talking)
        {
            ScreenKit.Glow(this, strip.GetCenter(), new Vector2(StripWidth * 1.5f, height * 2.6f), ScreenKit.Fade(Palette.Gold, 0.28f));
        }

        ScreenKit.Surface(this, strip, 0.95f, 28);
        if (_talking)
        {
            DrawRect(new Rect2(StripLeft + 28, strip.Position.Y, StripWidth - 56, 4), Palette.Gold);
        }

        if (_heardLeft > 0 && !_talking)
        {
            return strip.Position.Y;
        }

        float mid = strip.GetCenter().Y;
        var button = new Vector2(StripLeft + 66, mid);
        DrawCircle(button, 36, _talking ? Palette.Gold : Palette.ZoneOutline);
        Microphone(button, _talking ? Palette.Navy : Palette.CloudWhite);

        const float from = StripLeft + 130;
        float step = (StripWidth - 162) / WaveBars;
        for (var i = 0; i < WaveBars; i++)
        {
            float x = from + (i * step);
            // Taller toward the newest sample; a living floor shows it is listening even in a pause.
            float level = _talking ? _wave[i] : 0;
            float idle = _talking ? 5 + (4 * Mathf.Sin((float)(_time * 9) + (i * 0.7f))) : 0;
            float h = Mathf.Max(5, idle + (level * (height - 36)));
            var colour = _talking ? ScreenKit.Fade(Palette.Gold, 0.45f + (0.55f * i / WaveBars)) : ScreenKit.Fade(Palette.CloudWhite, 0.32f);
            DrawRect(new Rect2(x, mid - (h / 2), step - 3.5f, h), colour);
        }

        return strip.Position.Y;
    }

    private void Microphone(Vector2 at, Color colour)
    {
        DrawLine(at + new Vector2(0, -14), at + new Vector2(0, -1), colour, 14);
        DrawCircle(at + new Vector2(0, -14), 7, colour);
        DrawCircle(at + new Vector2(0, -1), 7, colour);
        DrawArc(at + new Vector2(0, -2), 14, 0, Mathf.Pi, 20, colour, 3.5f, true);
        DrawLine(at + new Vector2(0, 12), at + new Vector2(0, 20), colour, 3.5f);
    }

    private void DrawHeard(float y, bool surface)
    {
        var tint = _mark switch
        {
            Mark.Good => Palette.Mint,
            Mark.Close => Palette.Gold,
            Mark.Bad => Palette.SignalRed,
            _ => Palette.CloudWhite,
        };
        float badge = _mark == Mark.None ? 0 : 96;
        float max = StripWidth - 72 - badge;
        int size = ScreenKit.FitSize(ScreenKit.Heavy, _heard, 92, max);
        float width = ScreenKit.Measure(ScreenKit.Heavy, _heard, size);
        float left = 960 - ((width + badge) / 2);
        float rise = Motion.Rise(Motion.At(_time - _heardAt, 0, 0.25), 24);
        if (surface)
        {
            ScreenKit.Surface(this, new Rect2(left - 36, y - 54 + rise, width + badge + 72, 108), 0.95f, 24);
        }

        ScreenKit.Text(this, _heard, left, y + rise, size, _unrecognised ? Palette.Dim : Palette.CloudWhite, max, ScreenKit.Heavy, HorizontalAlignment.Left);
        if (_mark == Mark.None)
        {
            return;
        }

        // A filled badge with a drawn shape: tick, wave ("about") or cross.
        var at = new Vector2(left + width + 58, y + rise);
        DrawCircle(at, 38, tint);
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

    private void DrawOrder(float y)
    {
        if (_orderLeft <= 0)
        {
            return;
        }

        var colour = _orderOnTime ? Palette.SkyBlue : Palette.Gold;
        float width = ScreenKit.Measure(ScreenKit.Heavy, _order, 44);
        float lead = _orderBot is null ? 0 : 68;
        float left = 960 - ((width + lead) / 2);
        float rise = Motion.Rise(Motion.At(_time - _orderAt, 0, 0.25), 20);
        ScreenKit.Surface(this, new Rect2(left - 26, y - 32 + rise, width + lead + 52, 64), 0.94f, 32);
        if (_orderBot is { } bot)
        {
            Glyphs.Emblem(this, bot, new Vector2(left + 24, y + rise), 28);
        }

        ScreenKit.Text(this, _order, left + lead, y + rise, 44, colour, 700, ScreenKit.Heavy, HorizontalAlignment.Left);
    }
}

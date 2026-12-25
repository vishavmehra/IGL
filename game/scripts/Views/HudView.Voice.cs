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
    private const float StripWidth = 600;
    private const float StripBottom = 1046;
    private const float KeysLeft = 718;

    private static readonly string[] KeyHelp =
    {
        Strings.UiKeysZones, Strings.UiKeysCounts, Strings.UiKeysOrders1, Strings.UiKeysOrders2,
    };

    private readonly Vector2[] _tick = new Vector2[3];

    private void DrawVoice()
    {
        float words;
        if (_keyboard)
        {
            DrawKeys();
            words = 772;
        }
        else
        {
            DrawWaveStrip();
            words = 846;
        }

        DrawOrder(_heardLeft > 0 ? words - 98 : words + 30);

        // While the button is held the strip is listening; old words step aside.
        if (_heardLeft > 0 && !_talking)
        {
            DrawHeard(words);
        }
    }

    // Keys straight on the shade, in one left-aligned column: no box.
    private void DrawKeys()
    {
        ScreenKit.Over(this, Strings.Get(Strings.UiBoardKeyboard), KeysLeft, 850, ScreenKit.Small, Palette.Gold);
        for (var i = 0; i < KeyHelp.Length; i++)
        {
            Glyphs.KeyLine(this, Strings.Get(KeyHelp[i]), KeysLeft, 898 + (i * 48), ScreenKit.Small, Palette.CloudWhite);
        }
    }

    private void DrawWaveStrip()
    {
        // The strip swells when it wakes: the button is felt even from the back of the queue.
        float t = Motion.Out(Motion.At(_time - _talkAt, 0, 0.25));
        float grow = Motion.Reduced ? (_talking ? 1 : 0) : _talking ? t : 1 - t;
        float height = 84 + (52 * grow);
        float width = StripWidth + (16 * grow);
        var strip = new Rect2(960 - (width / 2), StripBottom - height, width, height);
        if (grow > 0)
        {
            ScreenKit.Glow(this, strip.GetCenter(), new Vector2(width * 1.5f, height * 2.8f), ScreenKit.Fade(Palette.Gold, 0.3f * grow));
        }

        ScreenKit.Surface(this, strip, 0.95f, height / 2);
        float mid = strip.GetCenter().Y;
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

    private void Microphone(Vector2 at, Color colour)
    {
        DrawLine(at + new Vector2(0, -14), at + new Vector2(0, -1), colour, 14);
        DrawCircle(at + new Vector2(0, -14), 7, colour);
        DrawCircle(at + new Vector2(0, -1), 7, colour);
        DrawArc(at + new Vector2(0, -2), 14, 0, Mathf.Pi, 20, colour, 3.5f, true);
        DrawLine(at + new Vector2(0, 12), at + new Vector2(0, 20), colour, 3.5f);
    }

    // The recognised words, set large straight over the scene.
    private void DrawHeard(float y)
    {
        var tint = _mark switch
        {
            Mark.Good => Palette.Mint,
            Mark.Close => Palette.Gold,
            Mark.Bad => Palette.SignalRed,
            _ => Palette.CloudWhite,
        };
        float badge = _mark == Mark.None ? 0 : 108;
        float max = 880 - badge;
        int size = ScreenKit.FitSize(ScreenKit.Heavy, _heard, 120, max);
        float width = ScreenKit.Measure(ScreenKit.Heavy, _heard, size);
        float left = 960 - ((width + badge) / 2);
        float rise = Motion.Rise(Motion.At(_time - _heardAt, 0, 0.25), 24);
        ScreenKit.Glow(this, new Vector2(960, y), new Vector2(width + badge + 420, 260), ScreenKit.Fade(Palette.Navy, 0.85f));
        ScreenKit.Over(this, _heard, left, y + rise, size, _unrecognised ? Palette.Dim : Palette.CloudWhite, max, ScreenKit.Heavy);
        if (_mark == Mark.None)
        {
            return;
        }

        // A filled badge with a drawn shape: tick, wave ("about") or cross.
        var at = new Vector2(left + width + 68, y + rise);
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

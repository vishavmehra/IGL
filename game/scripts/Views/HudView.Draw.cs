using Godot;
using IGL.Core.Config;

namespace IGL.Game.Views;

public partial class HudView
{
    private const float HeardY = 800f;
    private const float OrderY = 731f;
    private const float TalkY = 882f;

    private static readonly Vector2[] Tick = { new(-18, 0), new(-6, 13), new(19, -15) };
    private static readonly Vector2[] CrossA = { new(-15, -15), new(15, 15) };
    private static readonly Vector2[] CrossB = { new(-15, 15), new(15, -15) };
    private static readonly Vector2[] Wave = { new(-18, -5), new(-9, -12), new(0, -8), new(9, -3), new(18, -11) };
    private static readonly float[] Bars = { 10f, 22f, 34f, 22f, 10f };

    // Large enough to read from a metre away; it sits in the empty corner under B SITE.
    private static readonly string[] KeyHelp =
    {
        Strings.UiBoardKeyboard, Strings.UiKeysZones, Strings.UiKeysCounts,
        Strings.UiKeysOrders1, Strings.UiKeysOrders2,
    };

    private string? _scoreLabel;

    public override void _Draw()
    {
        if (_host is null)
        {
            return;
        }

        DrawTop();
        DrawScore();
        DrawFeedback();
        DrawTalk();
        DrawSquadCards();
        DrawCaptions();
        DrawHints();
        DrawPopup();
        DrawRoundResult();
    }

    private void DrawRoundResult()
    {
        if (!_resolving || _roundResult.Length == 0)
        {
            return;
        }

        // Words and a signed score carry the result; the colour only reinforces it.
        var colour = _roundWon ? Palette.Mint : Palette.SignalRed;
        var panel = new Rect2(610, 440, 700, 200);
        DrawRect(panel, Palette.Navy);
        DrawRect(panel, colour, false, 6f);
        MapDraw.Centred(this, new Vector2(960, 505), _roundResult, 96, colour);
        MapDraw.Centred(this, new Vector2(960, 592), _roundScore, 52, Palette.Gold);
    }

    private void DrawTop()
    {
        if (_round.Length > 0)
        {
            MapDraw.Centred(this, new Vector2(960, 42), _round, 44, Palette.CloudWhite);
        }

        if (_tenths >= 0)
        {
            // A clock face beside the seconds, so the number needs no words.
            var colour = _tenths <= 30 ? Palette.SignalRed : Palette.Gold;
            var clock = new Vector2(905, 97);
            DrawArc(clock, 17f, 0f, Mathf.Tau, 32, colour, 4f, true);
            DrawLine(clock, clock + new Vector2(0, -11), colour, 4f);
            DrawLine(clock, clock + new Vector2(8, 0), colour, 4f);
            MapDraw.Text(this, new Vector2(938, 116), _hitIn, 56, colour);
        }
    }

    private void DrawScore()
    {
        _scoreLabel ??= Strings.Get(Strings.UiResultScore);
        MapDraw.Text(this, new Vector2(1880 - MapDraw.Width(_scoreLabel, 28), 40), _scoreLabel, 28, MapDraw.Dim);
        MapDraw.Text(this, new Vector2(1880 - MapDraw.Width(_score, 72), 108), _score, 72, Palette.Gold);
    }

    private void DrawFeedback()
    {
        if (_orderLeft > 0f)
        {
            var colour = _orderOnTime ? Palette.SkyBlue : Palette.Gold;
            var width = MapDraw.Width(_order, 36) + 56f;
            var box = new Rect2(960 - (width / 2f), OrderY - 26, width, 52);
            DrawRect(box, MapDraw.Panel);
            DrawRect(box, colour, false, 3f);
            MapDraw.Centred(this, new Vector2(960, OrderY), _order, 36, colour);
        }

        if (_heardLeft <= 0f)
        {
            return;
        }

        var tint = _mark switch
        {
            Mark.Good => Palette.Mint,
            Mark.Close => Palette.Gold,
            Mark.Bad => Palette.SignalRed,
            _ => Palette.CloudWhite,
        };

        // Long utterances shrink rather than run into the sites.
        var size = 56;
        while (size > 32 && MapDraw.Width(_heard, size) > 700f)
        {
            size -= 4;
        }

        var text = MapDraw.Width(_heard, size);
        var mark = _mark == Mark.None ? 0f : 64f;
        var panel = new Rect2(960 - ((text + mark) / 2f) - 28, HeardY - 40, text + mark + 56, 80);
        DrawRect(panel, MapDraw.Panel);
        DrawRect(panel, tint, false, 4f);
        var left = 960 - ((text + mark) / 2f);
        MapDraw.Text(this, new Vector2(left, HeardY + (size * 0.36f)), _heard, size, Palette.CloudWhite);
        if (_mark == Mark.None)
        {
            return;
        }

        // Tick or cross drawn as shapes: verdict never depends on colour or on the font having the glyph.
        DrawSetTransform(new Vector2(left + text + 40, HeardY), 0f, Vector2.One);
        if (_mark == Mark.Bad)
        {
            DrawPolyline(CrossA, tint, 8f, true);
            DrawPolyline(CrossB, tint, 8f, true);
        }
        else if (_mark == Mark.Close)
        {
            // "About": a near miss must not differ from a hit by colour alone.
            DrawPolyline(Wave, tint, 7f, true);
            DrawSetTransform(new Vector2(left + text + 40, HeardY + 16), 0f, Vector2.One);
            DrawPolyline(Wave, tint, 7f, true);
        }
        else
        {
            DrawPolyline(Tick, tint, 8f, true);
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawTalk()
    {
        if (_keyboard)
        {
            DrawKeyHelp();
            return;
        }

        var colour = _talking ? Palette.SkyBlue : MapDraw.Dim;
        var pill = new Rect2(880, TalkY - 28, 160, 56);
        DrawRect(pill, _talking ? new Color(Palette.SkyBlue, 0.3f) : MapDraw.Panel);
        DrawRect(pill, colour, false, _talking ? 5f : 2f);

        // Microphone, then bars that stand up only while the button is held. Not a level meter.
        DrawRect(new Rect2(903, TalkY - 18, 14, 22), colour);
        DrawArc(new Vector2(910, TalkY + 1), 13f, 0f, Mathf.Pi, 16, colour, 3f, true);
        DrawLine(new Vector2(910, TalkY + 14), new Vector2(910, TalkY + 20), colour, 3f);
        for (var i = 0; i < Bars.Length; i++)
        {
            var height = _talking ? Bars[i] : 6f;
            DrawRect(new Rect2(942 + (i * 18), TalkY - (height / 2f), 10, height), colour);
        }
    }

    private void DrawKeyHelp()
    {
        var panel = new Rect2(1270, 856, 620, 208);
        DrawRect(panel, MapDraw.Panel);
        DrawRect(panel, Palette.Gold, false, 3f);
        for (var i = 0; i < KeyHelp.Length; i++)
        {
            var at = new Vector2(panel.Position.X + 22, panel.Position.Y + 38 + (i * 39));
            MapDraw.Text(this, at, Strings.Get(KeyHelp[i]), 32, i == 0 ? Palette.Gold : Palette.CloudWhite);
        }
    }

    private void DrawSquadCards()
    {
        for (var i = 0; i < _botNames.Length; i++)
        {
            var card = new Rect2(40 + (i * 184), 956, 172, 100);
            DrawRect(card, MapDraw.Panel);
            DrawRect(card, new Color(Palette.SkyBlue, 0.7f), false, 3f);
            MapDraw.FriendlyMarker(this, card.Position + new Vector2(30, 32), 0f);
            MapDraw.Text(this, card.Position + new Vector2(58, 43), _botNames[i], 30, Palette.CloudWhite);
            if (_botOrders[i].Length > 0)
            {
                MapDraw.Centred(this, card.Position + new Vector2(86, 74), _botOrders[i], 24, Palette.Gold);
            }
        }
    }

    private void DrawCaptions()
    {
        if (_captionNewLeft > 0f)
        {
            DrawCaption(890, _speakerNew, _captionNew);
        }

        if (_captionOldLeft > 0f)
        {
            DrawCaption(932, _speakerOld, _captionOld);
        }
    }

    private void DrawCaption(float baseline, string speaker, string line)
    {
        var name = MapDraw.Width(speaker, 32);
        DrawRect(new Rect2(40, baseline - 31, name + MapDraw.Width(line, 32) + 36, 40), MapDraw.Panel);
        MapDraw.Text(this, new Vector2(52, baseline), speaker, 32, Palette.SkyBlue);
        MapDraw.Text(this, new Vector2(64 + name, baseline), line, 32, Palette.CloudWhite);
    }

    private void DrawHints()
    {
        if (_keyboard)
        {
            // The key list owns the bottom right, and only one line fits between the heard panel
            // and the bots on the fallback spot, so the newest hint takes it.
            DrawHint(890, _hintFirst);
            return;
        }

        DrawHint(1030, _hintFirst);
        DrawHint(968, _hintSecond);
    }

    private void DrawHint(float baseline, string hint)
    {
        if (hint.Length == 0)
        {
            return;
        }

        var width = MapDraw.Width(hint, 32);
        var right = _keyboard ? 925 + (width / 2f) + 20 : 1880;
        var panel = new Rect2(right - width - 40, baseline - 38, width + 40, 54);
        DrawRect(panel, MapDraw.Panel);
        DrawRect(panel, Palette.Gold, false, 3f);
        MapDraw.Text(this, new Vector2(right - width - 20, baseline), hint, 32, Palette.CloudWhite);
    }

    private void DrawPopup()
    {
        if (_popupLeft <= 0f)
        {
            return;
        }

        var age = 1f - (_popupLeft / PopupSeconds);
        var colour = _popupGain ? Palette.Gold : Palette.SignalRed;
        colour.A = Mathf.Clamp(_popupLeft * 3f, 0f, 1f);
        // Under the score: nothing on the map sits there, so it never hides a label or a silhouette.
        MapDraw.Centred(this, new Vector2(1800, 185 - (30 * age)), _popup, 60, colour);
    }
}

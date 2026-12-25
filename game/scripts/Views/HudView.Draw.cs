using Godot;
using IGL.Core.Config;
using IGL.Core.Squad;

namespace IGL.Game.Views;

/// <summary>Quiet edges over the table: round and hit at the top, score, squad, captions and hints.</summary>
public partial class HudView
{
    private const float CardWidth = 142;
    private const float CardTop = 896;

    private string? _scoreLabel;

    public override void _Draw()
    {
        if (_host is null)
        {
            return;
        }

        // Ink at the edges only, so text reads over bright cloud and the table stays clear.
        Shade();
        DrawScore();
        DrawSquad();
        DrawCaptions();
        DrawHints();
        DrawVoice();
        if (_intro)
        {
            DrawRoundTitle();
        }
        else
        {
            DrawTop();
            DrawRoundResult();
        }
    }

    private void Shade()
    {
        var clear = ScreenKit.Fade(Palette.Navy, 0);
        ScreenKit.Bands(this, 830, ScreenKit.Height, clear, ScreenKit.Fade(Palette.Navy, 0.6f));
        ScreenKit.Glow(this, new Vector2(1900, 20), new Vector2(820, 420), ScreenKit.Fade(Palette.Navy, 0.75f));
    }

    // Round and time to the hit are one hanging plate, the strongest thing at the top.
    private void DrawTop()
    {
        if (_round.Length == 0)
        {
            return;
        }

        bool timed = _tenths >= 0;
        var plate = new Rect2(744, -30, 432, timed ? 176 : 98);
        ScreenKit.Surface(this, plate, 0.94f, 22);
        ScreenKit.Text(this, _round, 960, 34, 34, Palette.CloudWhite, 400, ScreenKit.Heavy);
        if (!timed)
        {
            return;
        }

        bool close = _tenths <= 30;
        var colour = close ? Palette.SignalRed : Palette.Gold;
        float width = ScreenKit.Measure(ScreenKit.Heavy, _hitIn, 108);
        var clock = new Vector2(960 - (width / 2) - 34, 100);
        float beat = close && !Motion.Reduced ? 1 + (0.18f * Mathf.Abs(Mathf.Sin((float)_time * Mathf.Pi))) : 1;
        DrawArc(clock, 20 * beat, 0, Mathf.Tau, 40, colour, 5, true);
        DrawLine(clock, clock + new Vector2(0, -12), colour, 5, true);
        DrawLine(clock, clock + new Vector2(9, 0), colour, 5, true);
        ScreenKit.Text(this, _hitIn, 960 + 18, 100, 108, colour, 320, ScreenKit.Heavy);
    }

    private void DrawScore()
    {
        _scoreLabel ??= Strings.Get(Strings.UiResultScore);
        float right = ScreenKit.Width - ScreenKit.Edge - 8;
        ScreenKit.Over(this, _scoreLabel, right, 36, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Right);
        ScreenKit.Over(this, _score, right, 104, 124, Palette.Gold, 420, ScreenKit.Heavy, HorizontalAlignment.Right);
        if (_popupLeft <= 0)
        {
            return;
        }

        float age = PopupSeconds - _popupLeft;
        var colour = _popupGain ? Palette.Gold : Palette.SignalRed;
        colour.A = Mathf.Clamp(_popupLeft * 3, 0, 1);
        float rise = Motion.Rise(Motion.At(age, 0, 0.3), 30);
        ScreenKit.Over(this, _popup, right, 200 + rise, 80, colour, 320, ScreenKit.Heavy, HorizontalAlignment.Right);
    }

    private void DrawSquad()
    {
        for (var i = 0; i < _botNames.Length; i++)
        {
            float x = ScreenKit.Edge + (i * (CardWidth + 8));
            float t = Motion.At(_time - _botChangedAt[i], 0, 0.45);
            // A new order hops the piece: it has weight and it answers.
            float hop = _botOrders[i].Length > 0 && !Motion.Reduced ? Mathf.Sin(t * Mathf.Pi) * 18 : 0;
            var card = new Rect2(x, CardTop - hop, CardWidth, 152);
            ScreenKit.Surface(this, card, 0.93f, 18);
            var centre = new Vector2(x + (CardWidth / 2), card.Position.Y + 8);
            Glyphs.Emblem(this, (BotId)i, centre, 40);
            ScreenKit.Text(this, _botNames[i], centre.X, card.Position.Y + 76, 40, Palette.CloudWhite, CardWidth - 12, ScreenKit.Heavy);
            var line = new Vector2(x + 30, card.Position.Y + 100);
            if (_botOrders[i].Length > 0)
            {
                DrawRect(new Rect2(line, new Vector2(CardWidth - 60, 3)), Palette.SkyBlue);
                ScreenKit.Text(this, _botOrders[i], centre.X, card.Position.Y + 128, ScreenKit.Small, Palette.Gold, CardWidth - 10, ScreenKit.Narrow);
            }
            else
            {
                DrawRect(new Rect2(line, new Vector2(CardWidth - 60, 3)), ScreenKit.Fade(Palette.CloudWhite, 0.18f));
            }
        }
    }

    private void DrawCaptions()
    {
        if (_captionNewLeft > 0)
        {
            DrawCaption(828, _speakerNew, _captionNew);
        }

        if (_captionOldLeft > 0)
        {
            DrawCaption(778, _speakerOld, _captionOld);
        }
    }

    private void DrawCaption(float y, string speaker, string line)
    {
        float x = ScreenKit.Edge + 8;
        float name = ScreenKit.Measure(ScreenKit.Heavy, speaker, 38);
        ScreenKit.Over(this, speaker, x, y, 38, Palette.SkyBlue, font: ScreenKit.Heavy);
        ScreenKit.Over(this, line, x + name + 14, y, ScreenKit.Body, Palette.CloudWhite, 560 - name);
    }

    private void DrawHints()
    {
        DrawHint(1006, _hintFirst, 1);

        // The newest hint is the one that matters; keyboard mode shows only that.
        if (!_keyboard)
        {
            DrawHint(930, _hintSecond, 0.8f);
        }
    }

    private void DrawHint(float y, string hint, float alpha)
    {
        if (hint.Length == 0)
        {
            return;
        }

        const float max = 544;
        float right = ScreenKit.Width - ScreenKit.Edge;
        float width = Mathf.Min(ScreenKit.Measure(ScreenKit.Bold, hint, ScreenKit.Body), max);
        var box = new Rect2(right - width - 52, y - 30, width + 52, 60);
        ScreenKit.Surface(this, box, 0.92f * alpha, 14);
        DrawRect(new Rect2(box.Position.X, box.Position.Y + 14, 5, 32), ScreenKit.Fade(Palette.Gold, alpha));
        ScreenKit.Text(this, hint, box.Position.X + 28, y, ScreenKit.Body, ScreenKit.Fade(Palette.CloudWhite, alpha), max, align: HorizontalAlignment.Left);
    }

    private void DrawRoundTitle()
    {
        if (_round.Length == 0)
        {
            return;
        }

        string[] parts = _round.Split(" \u2014 ", 2);
        float t = Motion.At(_time - _roundAt, 0, 0.45);
        float alpha = Motion.Out(t);
        float slide = Motion.Reduced ? 0 : (1 - Motion.Land(t)) * -260;
        var ink = ScreenKit.Fade(Palette.Navy, 0.88f * alpha);
        var clear = ScreenKit.Fade(Palette.Navy, 0.1f * alpha);
        DrawPolygon(new[] { new Vector2(0, 270), new Vector2(1920, 310), new Vector2(1920, 650), new Vector2(0, 690) },
            new[] { ink, clear, clear, ink });
        ScreenKit.Over(this, parts[0], ScreenKit.Margin + slide, 440, 290, ScreenKit.Fade(Palette.CloudWhite, alpha), 1300, ScreenKit.Heavy);
        DrawRect(new Rect2(ScreenKit.Margin + slide, 578, 150, 10), ScreenKit.Fade(Palette.Gold, alpha));
        if (parts.Length > 1)
        {
            ScreenKit.Over(this, parts[1], ScreenKit.Margin + 180 + slide, 590, 96, ScreenKit.Fade(Palette.Gold, alpha), font: ScreenKit.Heavy);
        }
    }

    private void DrawRoundResult()
    {
        if (!_resolving || _roundResult.Length == 0)
        {
            return;
        }

        float t = Motion.At(_time - _resolveAt, 0, 0.45);
        float alpha = Motion.Out(t);
        var colour = ScreenKit.Fade(_roundWon ? Palette.Mint : Palette.SignalRed, alpha);
        var ink = ScreenKit.Fade(Palette.Navy, 0.9f * alpha);
        var clear = ScreenKit.Fade(Palette.Navy, 0);
        ScreenKit.Bands(this, 240, 360, clear, ink);
        ScreenKit.Bands(this, 360, 640, ink, ink);
        ScreenKit.Bands(this, 640, 760, ink, clear);

        int size = Motion.Reduced ? 250 : (int)(250 * (1.18f - (0.18f * Motion.Land(t))));
        float width = ScreenKit.Measure(ScreenKit.Heavy, _roundResult, size);
        float left = 960 - ((width + 190) / 2);
        var mark = new Vector2(left + 70, 462);
        DrawArc(mark, 72, 0, Mathf.Tau, 48, colour, 10, true);
        // Shape first: a tick or a cross, so the colour is never the only message.
        if (_roundWon)
        {
            Icons.Check(this, mark, 38, colour);
        }
        else
        {
            DrawLine(mark + new Vector2(-30, -30), mark + new Vector2(30, 30), colour, 14, true);
            DrawLine(mark + new Vector2(-30, 30), mark + new Vector2(30, -30), colour, 14, true);
        }

        ScreenKit.Text(this, _roundResult, left + 190, 462, size, colour, 1500, ScreenKit.Heavy, HorizontalAlignment.Left);
        ScreenKit.Text(this, _roundScore, 960, 628, 56, ScreenKit.Fade(Palette.Gold, alpha));
    }
}

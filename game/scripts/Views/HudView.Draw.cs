using Godot;
using IGL.Core.Config;
using IGL.Core.Squad;

namespace IGL.Game.Views;

/// <summary>Quiet edges over the table: round and hit at the top, score, squad, captions and hints.</summary>
public partial class HudView
{
    private const float PieceWidth = 150;
    private const float PieceY = 934;

    private string? _scoreLabel;

    public override void _Draw()
    {
        if (_host is null)
        {
            return;
        }

        // Ink at the edges only, so text reads over bright cloud and the table stays clear.
        Shade();
        // A replayed frame carries the score of its own moment, which would read as the player's total.
        if (!Replaying)
        {
            DrawScore();
        }

        DrawCaptions();
        if (Replaying)
        {
            // The title and the time bar belong to the replay screen; no orders row, keys or clock.
            if (_heardLeft > 0 || _orderLeft > 0 || VoicePlaying)
            {
                DrawVoice();
            }

            return;
        }

        DrawSquad();

        // The round result takes the feedback place, so the table and its names stay clear.
        if (!(_resolving && _roundResult.Length > 0))
        {
            DrawHints();
            DrawVoice();
        }
        else if (_heardLeft > 0 && _heardAt >= _resolveAt)
        {
            DrawTooLate();
        }

        if (_intro)
        {
            DrawRoundTitle();
        }
        else
        {
            // The result takes the top; the sites stay in view under it.
            if (_resolving && _roundResult.Length > 0)
            {
                DrawRoundResult();
            }
            else
            {
                DrawTop();
                DrawLastCall();
            }
        }
    }

    // Top left, the one corner with neither table, figures, clock nor words. It comes and goes once
    // (no flashing, design-doc 21); with reduced motion it only fades.
    private void DrawLastCall()
    {
        float age = (float)(_time - _lastCallAt);
        if (age >= LastCallSeconds)
        {
            return;
        }

        float alpha = Mathf.Min(Motion.Out(Motion.At(age, 0, 0.25)), Mathf.Clamp((LastCallSeconds - age) / 0.3f, 0, 1));
        float slide = Motion.Reduced ? 0 : (1 - Motion.Land(Motion.At(age, 0, 0.35))) * -200;
        float x = ScreenKit.Edge + 16 + slide;
        ScreenKit.Glow(this, new Vector2(x + 300, 110), new Vector2(900, 320), ScreenKit.Fade(Palette.Navy, 0.85f * alpha));
        ScreenKit.Over(this, Strings.Get(Strings.UiLastCall), x, 108, 140, ScreenKit.Fade(Palette.Gold, alpha), 620, ScreenKit.Heavy);
        DrawRect(new Rect2(x, 190, 150, 10), ScreenKit.Fade(Palette.CloudWhite, alpha));
    }

    private void Shade()
    {
        var clear = ScreenKit.Fade(Palette.Navy, 0);
        ScreenKit.Bands(this, 760, 900, clear, ScreenKit.Fade(Palette.Navy, 0.35f));
        ScreenKit.Bands(this, 900, ScreenKit.Height, ScreenKit.Fade(Palette.Navy, 0.35f), ScreenKit.Fade(Palette.Navy, 0.8f));
        ScreenKit.Glow(this, new Vector2(1920, 0), new Vector2(980, 520), ScreenKit.Fade(Palette.Navy, 0.7f));
        ScreenKit.Glow(this, new Vector2(0, 0), new Vector2(1300, 380), ScreenKit.Fade(Palette.Navy, 0.4f));
    }

    // Round and time to the hit are one hanging plate, the strongest thing at the top.
    private void DrawTop()
    {
        if (_round.Length == 0)
        {
            return;
        }

        bool timed = _tenths >= 0;
        // Ink light behind it instead of a plate. Compact: the tower stands just below.
        ScreenKit.Glow(this, new Vector2(960, 20), new Vector2(760, timed ? 260 : 170), ScreenKit.Fade(Palette.Navy, 0.6f));
        ScreenKit.Over(this, _round, 960, 48, 32, Palette.CloudWhite, 500, ScreenKit.Heavy, HorizontalAlignment.Center);
        if (!timed)
        {
            return;
        }

        bool close = _tenths <= 30;
        var colour = close ? Palette.SignalRed : Palette.Gold;
        float width = ScreenKit.FiguresWidth(_hitIn, 80);
        var clock = new Vector2(960 - (width / 2) - 12, 114);
        float beat = close && !Motion.Reduced ? 1 + (0.18f * Mathf.Abs(Mathf.Sin((float)_time * Mathf.Pi))) : 1;
        DrawArc(clock, 15 * beat, 0, Mathf.Tau, 40, colour, 4, true);
        DrawLine(clock, clock + new Vector2(0, -9), colour, 4, true);
        DrawLine(clock, clock + new Vector2(7, 0), colour, 4, true);
        ScreenKit.Figures(this, _hitIn, 960 + 14, 114, 80, colour, HorizontalAlignment.Center);
    }

    private void DrawScore()
    {
        _scoreLabel ??= Strings.Get(Strings.UiResultScore);
        float right = ScreenKit.Width - ScreenKit.Edge - 16;
        ScreenKit.Over(this, _scoreLabel, right, 40, ScreenKit.Small, Palette.Dim, align: HorizontalAlignment.Right);
        ScreenKit.Figures(this, _score, right, 120, 124, Palette.Gold, HorizontalAlignment.Right);
        if (_popupLeft <= 0)
        {
            return;
        }

        float age = PopupSeconds - _popupLeft;
        var colour = _popupGain ? Palette.Gold : Palette.SignalRed;
        colour.A = Mathf.Clamp(_popupLeft * 3, 0, 1);
        float rise = Motion.Rise(Motion.At(age, 0, 0.3), 30);
        ScreenKit.Over(this, _popup, right, 216 + rise, 80, colour, 320, ScreenKit.Heavy, HorizontalAlignment.Right);
        if (_popupReason.Length > 0)
        {
            ScreenKit.Over(this, _popupReason, right, 260 + rise, ScreenKit.Small, colour, align: HorizontalAlignment.Right);
        }
    }

    // The four are pieces standing on the edge of the table, not cards.
    private void DrawSquad()
    {
        for (var i = 0; i < _botNames.Length; i++)
        {
            float x = ScreenKit.Edge + (i * PieceWidth) + (PieceWidth / 2);
            float t = Motion.At(_time - _botChangedAt[i], 0, 0.45);
            bool ordered = _botOrders[i].Length > 0;
            // A new order hops the piece: it has weight and it answers.
            float hop = ordered && !Motion.Reduced ? Mathf.Sin(t * Mathf.Pi) * 22 : 0;
            ScreenKit.Glow(this, new Vector2(x + 8, PieceY + 40), new Vector2(130, 34), ScreenKit.Fade(Palette.Navy, 0.9f));
            Glyphs.Emblem(this, (BotId)i, new Vector2(x, PieceY - hop), 44);
            ScreenKit.Over(this, _botNames[i], x, 1006, 40, Palette.CloudWhite, PieceWidth - 8, ScreenKit.Heavy, HorizontalAlignment.Center);
            if (ordered)
            {
                ScreenKit.Over(this, _botOrders[i], x, 1048, ScreenKit.Small, Palette.Gold, PieceWidth - 6, ScreenKit.Narrow, HorizontalAlignment.Center);
            }
            else
            {
                DrawRect(new Rect2(x - 18, 1046, 36, 4), ScreenKit.Fade(Palette.CloudWhite, 0.25f));
            }
        }
    }

    private void DrawCaptions()
    {
        if (_captionNewLeft > 0)
        {
            DrawCaption(842, _captionNew);
        }

        if (_captionOldLeft > 0)
        {
            DrawCaption(790, _captionOld);
        }
    }

    // Bottom left above the squad, newest lowest (content.md 8).
    private void DrawCaption(float y, string lineId) => Caption.Draw(this, lineId, ScreenKit.Edge + 16, y, 500);

    private void DrawHints()
    {
        DrawHint(1008, _hintFirst, 1);

        // The newest hint is the one that matters; keyboard mode shows only that.
        if (!_keyboard)
        {
            DrawHint(948, _hintSecond, 0.75f);
        }
    }

    private void DrawHint(float y, string hint, float alpha)
    {
        if (hint.Length == 0)
        {
            return;
        }

        const float max = 520;
        float right = ScreenKit.Width - ScreenKit.Edge - 16;
        // Only the long keyboard hints need two lines, and keyboard mode shows one hint, so they have room.
        string[] lines = ScreenKit.Lines(ScreenKit.Bold, hint, ScreenKit.Body, max);
        float width = 0;
        foreach (var line in lines)
        {
            width = Mathf.Max(width, Mathf.Min(ScreenKit.Measure(ScreenKit.Bold, line, ScreenKit.Body), max));
        }

        float top = y - ((lines.Length - 1) * 40);
        DrawRect(new Rect2(right - width - 24, top - 17, 5, y - top + 34), ScreenKit.Fade(Palette.Gold, alpha));
        for (var i = 0; i < lines.Length; i++)
        {
            ScreenKit.Over(this, lines[i], right, top + (i * 40), ScreenKit.Body, ScreenKit.Fade(Palette.CloudWhite, alpha), max, align: HorizontalAlignment.Right);
        }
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
        var ink = ScreenKit.Fade(Palette.Navy, 0.82f * alpha);
        var clear = ScreenKit.Fade(Palette.Navy, 0);
        ScreenKit.Bands(this, 190, 330, clear, ink);
        ScreenKit.Bands(this, 330, 660, ink, ink);
        ScreenKit.Bands(this, 660, 800, ink, clear);
        ScreenKit.Over(this, parts[0], ScreenKit.Margin + slide, 420, 300, ScreenKit.Fade(Palette.CloudWhite, alpha), 1300, ScreenKit.Heavy);
        DrawRect(new Rect2(ScreenKit.Margin + slide, 630, 150, 10), ScreenKit.Fade(Palette.Gold, alpha));
        if (parts.Length > 1)
        {
            ScreenKit.Over(this, parts[1], ScreenKit.Margin + 184 + slide, 634, 100, ScreenKit.Fade(Palette.Gold, alpha), font: ScreenKit.Heavy);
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
        ScreenKit.Glow(this, new Vector2(1100, 990), new Vector2(1900, 420), ScreenKit.Fade(Palette.Navy, 0.9f * alpha));

        // Along the bottom, where the voice strip stands: neither site nor any name is covered.
        float slam = Motion.Reduced ? 1 : 1.18f - (0.18f * Motion.Land(t));
        float left = 660;
        var mark = new Vector2(left + 50, 980);
        DrawArc(mark, 48, 0, Mathf.Tau, 48, colour, 9, true);
        // Shape first: a tick or a cross, so the colour is never the only message.
        if (_roundWon)
        {
            Icons.Check(this, mark, 26, colour);
        }
        else
        {
            DrawLine(mark + new Vector2(-20, -20), mark + new Vector2(20, 20), colour, 12, true);
            DrawLine(mark + new Vector2(-20, 20), mark + new Vector2(20, -20), colour, 12, true);
        }

        // Scaled, not resized: every new font size is another glyph atlas kept for the life of the game.
        DrawSetTransform(new Vector2(left + 130, 980) * (1 - slam), 0, new Vector2(slam, slam));
        ScreenKit.Text(this, _roundResult, left + 130, 980, 140, colour, 720, ScreenKit.Heavy, HorizontalAlignment.Left);
        DrawSetTransform(Vector2.Zero);
        ScreenKit.Over(this, _roundScore, ScreenKit.Width - ScreenKit.Edge - 16, 990, 40, ScreenKit.Fade(Palette.Gold, alpha), 360, align: HorizontalAlignment.Right);
    }
}

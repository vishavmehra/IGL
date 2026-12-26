using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Game.Views;

/// <summary>Coaching and tips, bottom right. A hint that names a zone or a site is set large.</summary>
public partial class HudView
{
    private const float HintRoom = 520;
    private const int Coaching = 80;

    private string _hintFirst = "";
    private string _hintSecond = "";
    private string _coachSmall = "";   // the reason, over the large order
    private string _coach = "";
    private string? _hintFirstId;
    private string? _hintSecondId;
    private ZoneId? _hintZone;
    private ZoneId? _hintSite;

    private void RefreshHints(SessionView view, bool modeChanged)
    {
        var first = view.Hints.Count > 0 ? view.Hints[view.Hints.Count - 1] : null;
        var second = view.Hints.Count > 1 ? view.Hints[view.Hints.Count - 2] : null;
        if (!modeChanged && first == _hintFirstId && second == _hintSecondId
            && view.HintZone == _hintZone && view.HintSite == _hintSite)
        {
            return;
        }

        (_hintFirstId, _hintSecondId, _hintZone, _hintSite) = (first, second, view.HintZone, view.HintSite);
        // A coaching line outranks a newer tip: it says what to do right now.
        var coach = Names(first) ? first : Names(second) ? second : null;
        var text = HintText(coach);
        var cut = text.IndexOf(". ", System.StringComparison.Ordinal);
        _coachSmall = cut > 0 ? text[..cut] : "";
        _coach = cut > 0 ? text[(cut + 2)..] : text;
        _hintFirst = first == coach ? "" : HintText(first);
        _hintSecond = second == coach ? "" : HintText(second);
        QueueRedraw();
    }

    private bool Names(string? hint) =>
        (hint == Strings.HintSayZone && _hintZone is not null) || (hint == Strings.HintGiveOrder && _hintSite is not null);

    private string HintText(string? hint) =>
        hint is null ? "" : hint.StartsWith("HINT_", System.StringComparison.Ordinal) || hint.StartsWith("UI_", System.StringComparison.Ordinal)
            ? Strings.Coach(hint, _keyboard, _hintZone, _hintSite)
            : hint;

    private void DrawHints()
    {
        if (_coach.Length > 0)
        {
            DrawCoach();
            return;
        }

        DrawHint(1008, _hintFirst, 1);

        // The newest hint is the one that matters; keyboard mode shows only that.
        if (!_keyboard)
        {
            DrawHint(948, _hintSecond, 0.75f);
        }
    }

    private void DrawCoach()
    {
        float right = ScreenKit.Width - ScreenKit.Edge - 16;
        ScreenKit.Glow(this, new Vector2(right - 220, 970), new Vector2(900, 320), ScreenKit.Fade(Palette.Navy, 0.85f));
        if (_coachSmall.Length > 0)
        {
            ScreenKit.Over(this, _coachSmall, right, 928, ScreenKit.Label, Palette.CloudWhite, HintRoom, align: HorizontalAlignment.Right);
        }

        ScreenKit.Over(this, _coach, right, 1002, Coaching, Palette.Gold, HintRoom, ScreenKit.Heavy, HorizontalAlignment.Right);
    }

    private void DrawHint(float y, string hint, float alpha)
    {
        if (hint.Length == 0)
        {
            return;
        }

        float right = ScreenKit.Width - ScreenKit.Edge - 16;
        // Only the long keyboard hints need two lines, and keyboard mode shows one hint, so they have room.
        string[] lines = ScreenKit.Lines(ScreenKit.Bold, hint, ScreenKit.Body, HintRoom);
        float width = 0;
        foreach (var line in lines)
        {
            width = Mathf.Max(width, Mathf.Min(ScreenKit.Measure(ScreenKit.Bold, line, ScreenKit.Body), HintRoom));
        }

        float top = y - ((lines.Length - 1) * 40);
        DrawRect(new Rect2(right - width - 24, top - 17, 5, y - top + 34), ScreenKit.Fade(Palette.Gold, alpha));
        for (var i = 0; i < lines.Length; i++)
        {
            ScreenKit.Over(this, lines[i], right, top + (i * 40), ScreenKit.Body, ScreenKit.Fade(Palette.CloudWhite, alpha), HintRoom, align: HorizontalAlignment.Right);
        }
    }
}

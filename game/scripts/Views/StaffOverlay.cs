using System.Collections.Generic;
using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Board;
using IGL.Game.Bridge;
using IGL.Game.Speech;
using GodotInput = Godot.InputEvent;

namespace IGL.Game.Views;

/// <summary>
/// Sits above every screen: the staff key list, the voice-offline banner and the confirmation
/// that protects the board. Add it last so it draws on top.
/// </summary>
public sealed partial class StaffOverlay : Control, IGameView
{
    private const double WipeSeconds = 0.4;

    private double _wipeLeft;

    private const string Chord = "Ctrl+Shift+ ";

    private IGameHost? _host;
    private Phase _phase = Phase.Attract;
    private bool _staffOpen;
    private bool _keyboard;
    private double _confirmLeft;

    /// <summary>Set false if the app maps the staff keys itself and calls the methods instead.</summary>
    public bool HandlesKeys { get; set; } = true;

    public bool StaffOpen => _staffOpen;

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 100;
    }

    public void Bind(IGameHost host)
    {
        _host = host;
        QueueRedraw();
    }

    public void OnEvent(GameEvent e)
    {
        if (e is ResetCompleted)
        {
            _staffOpen = false;
            _confirmLeft = 0;
            QueueRedraw();
        }
    }

    public void Refresh(SessionView view)
    {
        if (Screen(view.Phase) != Screen(_phase))
        {
            _wipeLeft = WipeSeconds;
        }

        _phase = view.Phase;
        _keyboard = view.KeyboardMode;
        QueueRedraw();
    }

    public void ToggleStaffScreen()
    {
        _staffOpen = !_staffOpen;
        QueueRedraw();
    }

    /// <summary>First call asks; a second one within the window clears today's board.</summary>
    public void RequestClear()
    {
        if (_host is null)
        {
            return;
        }

        if (_confirmLeft > 0)
        {
            _confirmLeft = 0;
            _host.Send(at => new StaffCommand(at, StaffCommandId.ClearBoard));
        }
        else
        {
            _confirmLeft = _host.Config.StaffConfirmSeconds;
        }

        QueueRedraw();
    }

    public override void _Input(GodotInput @event)
    {
        if (!HandlesKeys || @event is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: true, ShiftPressed: true } key)
        {
            return;
        }

        if (key.Keycode == Key.L)
        {
            RequestClear();
        }
        else if (key.Keycode == Key.M)
        {
            ToggleStaffScreen();
        }
        else if (key.Keycode == Key.S)
        {
            // The board window is its own viewport, so it never receives the main window's keys.
            GetParent().GetChildren().OfType<LeaderboardWindow>().FirstOrDefault()?.NextScreen();
        }
        else
        {
            return;
        }

        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        if (_wipeLeft > 0)
        {
            _wipeLeft -= delta;
            QueueRedraw();
        }

        if (_confirmLeft > 0)
        {
            _confirmLeft -= delta;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_host is null)
        {
            return;
        }

        PaintWipe();

        // Rounds have their own HUD along the top, so the banner stays off them.
        if ((_keyboard || !_host.VoiceAvailable) && !MapDraw.InMatch(_phase))
        {
            // As wide as its words and no wider: it has to fit beside the title and the board's table,
            // which starts at the very top, so on that screen it moves to the empty left edge.
            string label = Strings.Get(Strings.UiKeyboardBanner);
            float words = ScreenKit.Measure(ScreenKit.Bold, label, ScreenKit.Small);
            float width = words + 92;
            float tab = _phase == Phase.LeaderboardShow ? ScreenKit.Edge : (ScreenKit.Width - width) / 2;
            ScreenKit.Surface(this, new Rect2(tab, -20, width, 74), 0.94f, 20);
            if (_host.VoiceWarning == Speech.Signal.VoiceReason.None)
            {
                DrawCircle(new Vector2(tab + 36, 26), 9, Palette.SignalRed);
            }
            else
            {
                Icons.MutedMic(this, new Vector2(tab + 36, 26), 17, Palette.SignalRed);   // not staff's choice
            }

            ScreenKit.Text(this, label, tab + 60 + (words / 2), 26, ScreenKit.Small, Palette.CloudWhite);
        }

        if (_staffOpen)
        {
            PaintStaff();
        }

        if (_confirmLeft > 0)
        {
            PaintConfirm();
        }
    }

    // The three round phases are one screen; everything else is its own.
    private static Phase Screen(Phase phase) =>
        phase is Phase.RoundLive or Phase.RoundResolve ? Phase.RoundIntro : phase;

    // Every change of screen passes through cloud: the new one is already there and the bank clears off it.
    private void PaintWipe()
    {
        if (_wipeLeft <= 0)
        {
            return;
        }

        float left = (float)(_wipeLeft / WipeSeconds);
        float cover = left * left;
        DrawRect(new Rect2(0, 0, ScreenKit.Width, ScreenKit.Height), ScreenKit.Fade(Palette.Navy, 0.92f * cover));
        if (Motion.Reduced)
        {
            return;
        }

        for (int i = 0; i < 9; i++)
        {
            float side = i % 2 == 0 ? -1 : 1;
            var at = new Vector2(960 + (side * (220 + ((i % 3) * 180) + ((1 - left) * 900))), 80 + (i * 118));
            ScreenKit.Glow(this, at, new Vector2(1300, 520), ScreenKit.Fade(new Color("9a93a8"), 0.55f * left));
        }
    }

    /// <summary>Why voice is off, in words for staff; null asks the speech source.</summary>
    public System.Func<string?>? VoiceReason { get; set; }

    private bool ModelMissing => GetParent().GetChildren().OfType<VoiceSpeechSource>().Any(s => s.ModelMissing);

    // The speech source is a sibling in the game; previews and dev runs have none.
    private string? SourceReason()
    {
        var source = GetParent().GetChildren().OfType<VoiceSpeechSource>().FirstOrDefault();
        return source?.Problem ?? (source?.SlowLoad == true ? Strings.Get(Strings.StaffSpeechSlow) : null);
    }

    private void PaintStaff()
    {
        const float x = ScreenKit.Margin;
        DrawRect(new Rect2(0, 0, ScreenKit.Width, ScreenKit.Height), Palette.Navy);

        // "STAFF — keys · keys" becomes a heading and one row per key.
        string[] head = Strings.Get(Strings.StaffTitle).Split(" \u2014 ", 2);
        ScreenKit.Over(this, head[0], x, 170, 176, Palette.Gold, font: ScreenKit.Heavy);
        string[] rows = head.Length > 1 ? head[1].Split(" \u00B7 ") : System.Array.Empty<string>();
        if (!_host!.VoiceAvailable)
        {
            rows = WithoutDeadKeys(rows);
        }

        float y = 190;
        foreach (string row in rows)
        {
            // The shared chord is named once, above its keys.
            string text = row;
            if (text.StartsWith(Chord, System.StringComparison.Ordinal))
            {
                text = text[Chord.Length..];
                ScreenKit.Over(this, Chord.TrimEnd(), x, 340, ScreenKit.Label, Palette.Dim);
            }

            Glyphs.KeyLine(this, text, 760, y, ScreenKit.Body, Palette.CloudWhite);
            DrawRect(new Rect2(760, y + 46, 1060, 1), ScreenKit.Fade(Palette.CloudWhite, 0.1f));
            y += 84;
        }

        // Where the board and the session log are, for whoever has to copy them off the booth PC.
        float line = 410;
        foreach (string part in Wrap(ProjectSettings.GlobalizePath("user://"), 620))
        {
            ScreenKit.Over(this, part, x, line, ScreenKit.Small, Palette.Dim);
            line += 40;
        }

        if (_host!.StorageProblem is { } problem)
        {
            Alarm(problem, x, 960);
        }

        if (!_host.VoiceAvailable)
        {
            Alarm((VoiceReason ?? SourceReason)() ?? Strings.Get(Strings.StaffMicMissing), x, 1040);
        }
    }

    // An error with a path or an exception in it can be long: it ends at y, on two lines if need be.
    private void Alarm(string text, float x, float y)
    {
        string[] lines = ScreenKit.Lines(ScreenKit.Bold, text, ScreenKit.Label, 1720);
        for (var i = 0; i < lines.Length; i++)
        {
            ScreenKit.Over(this, lines[i], x, y - ((lines.Length - 1 - i) * 44), ScreenKit.Label, Palette.SignalRed, 1720);
        }
    }

    // STAFF_TITLE lists the finished game's keys. Without a microphone there is no mic test or mic
    // to cycle, keyboard mode cannot be turned off, and M only opens and closes this list.
    // A path has no spaces, so it breaks after a slash and never shrinks.
    private static IEnumerable<string> Wrap(string path, float width)
    {
        string line = "";
        foreach (string part in path.TrimEnd('/').Split('/'))
        {
            string next = line.Length == 0 ? part : line + "/" + part;
            if (line.Length > 0 && ScreenKit.Measure(ScreenKit.Narrow, next + "/", ScreenKit.Small) > width)
            {
                yield return line + "/";
                next = part;
            }

            line = next;
        }

        yield return line + "/";
    }

    // A key is left out only when pressing it would do nothing: K while keyboard mode is forced, D
    // without a speech model, S with one monitor.
    private string[] WithoutDeadKeys(string[] rows) => rows
        .Where(r => !(r.StartsWith("D ", System.StringComparison.Ordinal) && ModelMissing)
                    && !r.StartsWith("K ", System.StringComparison.Ordinal)
                    // With one monitor there is nothing to move or swap.
                    && (DisplayServer.GetScreenCount() > 1 || !r.StartsWith("S ", System.StringComparison.Ordinal)))
        .Select(r => r.StartsWith("M ", System.StringComparison.Ordinal) ? Strings.Get(Strings.StaffListKey) : r)
        .ToArray();

    private void PaintConfirm()
    {
        var box = new Rect2(260, 420, 1400, 240);
        DrawRect(new Rect2(0, 0, ScreenKit.Width, ScreenKit.Height), ScreenKit.Fade(Palette.Navy, 0.6f));
        ScreenKit.Panel(this, box, Palette.Navy, Palette.SignalRed, 8, 24);
        ScreenKit.Text(this, Strings.Get(Strings.StaffConfirmClear), 960, 516, 72, Palette.CloudWhite, 1300, ScreenKit.Heavy);
        ScreenKit.TimeBar(this, new Rect2(360, 600, 1200, 12), _confirmLeft / _host!.Config.StaffConfirmSeconds, Palette.SignalRed);
    }
}

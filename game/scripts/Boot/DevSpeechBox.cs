#if DEBUG
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Views;

namespace IGL.Game.Boot;

/// <summary>Dev builds only. F5 opens a box; a typed phrase is heard as if it had been spoken.</summary>
public sealed partial class DevSpeechBox : CanvasLayer
{
    private readonly LineEdit _box = new() { PlaceholderText = "type a phrase, Enter to say it (F5 closes)" };
    private CoreHost _host = null!;

    public void Setup(CoreHost host) => _host = host;

    public override void _Ready()
    {
        Layer = 10;
        Visible = false;
        _box.Position = new Vector2(20, 1020);
        _box.Size = new Vector2(700, 44);
        _box.AddThemeFontSizeOverride("font_size", UiFactory.FontSmall);
        _box.KeepEditingOnTextSubmit = true;
        _box.TextSubmitted += Say;
        AddChild(_box);
    }

    public override void _Input(Godot.InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F5 })
        {
            Visible = !Visible;
            if (Visible)
            {
                _box.GrabFocus();
            }
            else
            {
                _box.ReleaseFocus();
            }

            GetViewport().SetInputAsHandled();
        }
    }

    private void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        // Core only times an onset while the button is down, so hold it around the phrase.
        _host.Send(at => new ButtonPressed(at));
        _host.Send(at => new SpeechOnset(at));
        _host.Send(at => new SpeechFinal(at, at, text, 1f));
        _host.Send(at => new ButtonReleased(at));
        _box.Clear();
    }
}
#endif

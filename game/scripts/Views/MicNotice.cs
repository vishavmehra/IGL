using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Boot;
using IGL.Game.Bridge;
using IGL.Game.Speech;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Views;

/// <summary>
/// Tells the player that the microphone is not heard, that the game went to the keyboard by itself,
/// and that voice is back.
/// </summary>
public sealed partial class MicNotice : Control, IGameView
{
    private const float BoxWidth = 760;

    private readonly MicNotices _notices = new();
    private IMicMonitor? _mic;
    private IGameHost? _host;
    private Phase _phase = Phase.Attract;
    private bool _keyboard;
    private MicSay _say;
    private (MicSay, VoiceReason, Phase, bool) _drawn;

    /// <summary>The words on the notice now, empty when there is none. For the developer checks.</summary>
    public string Showing => _say switch
    {
        MicSay.Off => Strings.Get(MicNotices.Title(_notices.Why)),
        MicSay.Back => Strings.Get(Strings.UiMicBack),
        MicSay.NoSound => Strings.Get(Strings.UiMicNoSound),
        _ => "",
    };

    /// <summary>The notice box is on screen: the HUD and the practice make room for it.</summary>
    internal static bool Up { get; private set; }

    public void Setup(IMicMonitor? mic) => _mic = mic;

    public void Bind(IGameHost host) => _host = host;

    public void OnEvent(GameEvent e)
    {
    }

    public void Refresh(SessionView view) => (_phase, _keyboard) = (view.Phase, view.KeyboardMode);

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 20; // above every screen, under the staff screen
    }

    public override void _Process(double delta)
    {
        if (_host is null)
        {
            return;
        }

        bool held = !_keyboard && Input.IsActionPressed(PlayerInput.Ptt);
        _say = _notices.Update(delta, _host.VoiceWarning, held, _mic?.SilentSeconds ?? 0);
        Up = _say != MicSay.Nothing;
        var state = (_say, _notices.Why, _phase, _keyboard);
        if (state != _drawn)
        {
            _drawn = state;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        var why = _notices.Why;
        bool match = MapDraw.InMatch(_phase);
        if (why != VoiceReason.None)
        {
            if (match)
            {
                // Beside the HUD's KEYBOARD MODE label: this keyboard round was not chosen by staff.
                Icons.MutedMic(this, new Vector2(690, 850), 18, Palette.SignalRed);
            }
            else if (_phase == Phase.Attract)
            {
                ScreenKit.Over(this, Strings.Get(MicNotices.Advice(why)), ScreenKit.Margin, 916, ScreenKit.Body, Palette.SkyBlue, 1100);
            }
        }

        if (_say == MicSay.Nothing)
        {
            return;
        }

        // In a round the top left is the one corner with no figures, clock, score or words on the table.
        float x = match ? 40 : ScreenKit.Width - 40 - BoxWidth;
        float y = match ? 24 : 80;
        bool two = _say == MicSay.Off;
        ScreenKit.Surface(this, new Rect2(x, y, BoxWidth, two ? 150 : 96), 0.96f, 24);
        var icon = new Vector2(x + 50, y + 48);
        if (_say == MicSay.Back)
        {
            Icons.Check(this, icon, 20, Palette.Mint);
        }
        else
        {
            Icons.MutedMic(this, icon, 26, Palette.SignalRed);
        }

        ScreenKit.Over(this, Showing, x + 96, y + 48, 52, Palette.CloudWhite, BoxWidth - 120, ScreenKit.Heavy);
        if (two)
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiMicKeys), x + 32, y + 112, ScreenKit.Small, Palette.Gold, BoxWidth - 64);
        }
    }
}

using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Speech;
using IGL.Game.Views;

namespace IGL.Game.Dev;

/// <summary>
/// Developer scene: the mic panel and meter with a fake microphone. Run with "-- &lt;folder&gt;" to
/// save one screenshot per case there and quit.
/// </summary>
public sealed partial class MicPreview : Node, IGameHost
{
    private sealed class FakeMic : IMicMonitor
    {
        public bool Working { get; set; } = true;
        public string? Problem { get; set; }
        public string Device { get; set; } = "";
        public IReadOnlyList<string> Devices { get; set; } = Array.Empty<string>();
        public double LevelDb { get; set; }
        public double FloorDb { get; set; }
        public bool Clipping { get; set; }
        public bool RoomTooLoud { get; set; }
        public string LastHeard { get; set; } = "";
        public void SelectDevice(string device) => Device = device;
    }

    private const string Headset = "Headset Microphone (USB Audio Device)";
    private const string Long = "Microphone Array (Intel Smart Sound Technology for Digital Microphones)";

    private readonly FakeMic _mic = new();
    private readonly List<IGameView> _views = new();
    private readonly List<(string Name, Phase Phase, Action Setup)> _cases = new();
    private MicPanel _panel = null!;
    private string? _folder;
    private int _index;
    private double _elapsed;

    public ArenaGraph Arena { get; } = new();

    public Balance Config { get; } = new();

    public LeaderboardData Board { get; } = new();

    public bool VoiceAvailable => true;

    public string? StorageProblem => null;

    public IReplayAudioSource? ReplayAudio => null;

    public void Send(Func<double, IGL.Core.Session.InputEvent> make) => GD.Print("sent ", make(0));

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        _folder = args.Length > 0 ? args[0] : null;

        // The panel goes in before the staff overlay on purpose: the key press must still reach both.
        _panel = new MicPanel();
        var meter = new MicMeter();
        _panel.Setup(_mic);
        meter.Setup(_mic);
        _panel.DeviceChosen += device => GD.Print("chosen: ", device);
        foreach (var view in new IGameView[] { new ArenaView(), new HudView(), new AttractView(), new BriefingView(), meter, _panel, new StaffOverlay() })
        {
            AddChild((Node)view);
            view.Bind(this);
            _views.Add(view);
        }

        _cases.Add(("mic_01_hud_idle", Phase.RoundLive, () => Set(-52)));
        _cases.Add(("mic_02_hud_held", Phase.RoundLive, () => { Set(-24); Input.ActionPress("ptt"); Busy(); }));
        _cases.Add(("mic_03_hud_clipping", Phase.RoundLive, () => { Set(-3); _mic.Clipping = true; Input.ActionPress("ptt"); Busy(); }));
        _cases.Add(("mic_04_calibrate_loud", Phase.Calibrate, () => { Set(-18); _mic.FloorDb = -16; _mic.RoomTooLoud = true; }));
        _cases.Add(("mic_05_briefing_loud", Phase.Briefing, () => { Set(-18); _mic.RoomTooLoud = true; }));
        _cases.Add(("mic_06_panel_with_keys", Phase.Attract, () => { Set(-26); _mic.LastHeard = "two b main"; Press(Key.M); }));
        _cases.Add(("mic_07_panel_warnings", Phase.Attract, () =>
        {
            Set(-2);
            _mic.Device = Long;
            _mic.FloorDb = -14;
            _mic.Clipping = _mic.RoomTooLoud = true;
            Press(Key.M);
        }));
        _cases.Add(("mic_08_panel_no_mic", Phase.Attract, () =>
        {
            Set(double.NegativeInfinity);
            _mic.FloorDb = double.NegativeInfinity;
            _mic.Device = "";
            _mic.Devices = Array.Empty<string>();
            _mic.Working = false;
            _mic.Problem = "No microphone found";
            Press(Key.M);
        }));
        _cases.Add(("mic_09_toast", Phase.RoundLive, () => { Set(-50); Press(Key.D); }));
        _cases.Add(("mic_10_confirm", Phase.Attract, () => { Set(-30); Press(Key.M); Press(Key.L); }));

        Show(0);
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        if (_elapsed < (_folder is null ? 4 : 1.0))
        {
            return;
        }

        if (_folder is not null)
        {
            Error error = GetViewport().GetTexture().GetImage().SavePng(_folder + "/" + _cases[_index].Name + ".png");
            GD.Print(_cases[_index].Name, ": ", error, " panel open ", _panel.Open);
        }

        if (_index + 1 < _cases.Count)
        {
            Show(_index + 1);
        }
        else if (_folder is not null)
        {
            GetTree().Quit();
        }
        else
        {
            Show(0);
        }
    }

    private static void Press(Key key) => Input.ParseInputEvent(
        new InputEventKey { Keycode = key, CtrlPressed = true, ShiftPressed = true, Pressed = true });

    private void Set(double level) => _mic.LevelDb = level;

    // The most crowded HUD: heard text, order, two captions and two hints beside the meter.
    private void Busy()
    {
        foreach (IGameView view in _views)
        {
            view.OnEvent(new UtteranceHeard(0, new ParsedUtterance(2, ZoneId.B_MAIN, null, "two b main", 1, false)));
            view.OnEvent(new OrderAccepted(0, OrderId.ROTATE_B, true, "Bravo"));
            view.OnEvent(new VoiceLineRequested(0, "VC_ROTATE_B", "Bravo"));
            view.OnEvent(new VoiceLineRequested(0, "VC_ROTATE_B", "Delta"));
        }
    }

    private void Show(int index)
    {
        _index = index;
        _elapsed = 0;
        Input.ActionRelease("ptt");
        _mic.Working = true;
        _mic.Problem = null;
        _mic.Devices = new[] { "Default", Headset, Long };
        _mic.Device = Headset;
        _mic.FloorDb = -52;
        _mic.Clipping = _mic.RoomTooLoud = false;
        _mic.LastHeard = "";
        foreach (IGameView view in _views)
        {
            view.OnEvent(new ResetCompleted(0));
            view.Refresh(State(Phase.Reset));
        }

        foreach (IGameView view in _views)
        {
            view.Refresh(State(_cases[index].Phase));
        }

        _cases[index].Setup();
    }

    private static SessionView State(Phase phase) =>
        new(0, phase, 3, 1, false, 4.2, Array.Empty<RevealView>(), Array.Empty<BotView>(),
            new ScoreSheet { Total = 1250 }, 0, null, null,
            phase == Phase.RoundLive ? new[] { "Name the zone and how many enemies you saw there", "Say: rotate B" } : Array.Empty<string>(), null);
}

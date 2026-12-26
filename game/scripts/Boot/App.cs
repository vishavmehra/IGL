using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Session;
using IGL.Game.Audio;
using IGL.Game.Board;
using IGL.Game.Bridge;
#if DEBUG
using IGL.Game.Dev;
#endif
using IGL.Game.Fx;
using IGL.Game.Playback;
using IGL.Game.Speech;
using IGL.Game.Views;

namespace IGL.Game.Boot;

/// <summary>Main scene: builds the game in the order of architecture.md 13.</summary>
public sealed partial class App : Control
{
    public override void _Ready()
    {
        // Alt+F4 and the close button must not end a booth; staff quit with Ctrl+Shift+Q.
        GetTree().AutoAcceptQuit = false;
        RenderingServer.SetDefaultClearColor(Palette.Navy);
        var settings = Settings.Load();
        var config = settings.VadMarginOverrideDb is { } margin
            ? new Balance { VadMarginDb = margin, VadLoudMarginDb = margin }
            : new Balance();
        var day = new SystemDayProvider();
        var board = "leaderboard.json";
        var realVoice = true;
        var fakeVoice = false;
        var logSessions = true;
#if DEBUG
        var dev = DevOptions.Parse();   // the automatic player; it never gets the real board or log
        if (dev is not null)
        {
            board = dev.Board;
            realVoice = dev.Mic || dev.Wav.Length > 0;
            fakeVoice = dev.Voice && !realVoice;
            logSessions = false;
            Settings.ReadOnly = true;
            settings = new Settings(false, false);
        }
#endif
        // Before any view is built: the board window places itself around the game's monitor.
        StaffHotkeys.RestoreGameScreen(settings.GameScreen);
        var seed = (ulong)DateTime.UtcNow.Ticks;
#if DEBUG
        seed = DevOptions.Seed() ?? (dev?.Auto == "stress" ? 1 : seed);   // --seed=<n> replays a session's rounds
#endif
        IAudioInput? input = null;
#if DEBUG
        var wav = dev is { Wav.Length: > 0 } ? new WavFeed(dev.Wav) : null;
        input = wav;
#endif
        var speech = CreateSpeech(config, settings, realVoice, fakeVoice, input);
        var store = new JsonLeaderboardStore(
            ProjectSettings.GlobalizePath("user://" + board), day, config);
        var engine = new SessionEngine(
            config, new SeededRngFactory(), store, day, seed);

        var host = new CoreHost();
        host.Setup(engine, config, store, speech);

        var views = CreateViews(speech as IMicMonitor, settings);
#if DEBUG
        if (dev?.Auto == "stress")
        {
            views.OfType<LeaderboardWindow>().First().ForceShow = true;   // also with one monitor
        }
#endif
        AddViews(views);

        var voice = new VoiceLinePlayer();
        var sfx = new SfxPlayer();
        var music = new MusicPlayer();
        var nodes = new List<IGameView> { voice, sfx, music };
        if (logSessions)
        {
            nodes.Add(new SessionLog());
        }

        foreach (var node in nodes)
        {
            AddChild((Node)node);
        }

        AddChild(host);
        // The arena views and HUD are fed through the live/replay/demo switch instead of by the host.
        var stage = views.Where(v => v is ArenaView or EnemyView or SquadView or ImpactFx).ToArray();
        var hud = views.OfType<HudView>().FirstOrDefault();
        var feed = new StageFeed(stage, hud, () => speech.Replay, host.Dispatch,
                                 () => host.Send(at => new ReplayFinished(at)));
        AddChild(feed);
        host.AddView(feed);

        foreach (var view in views.Where(v => !stage.Contains(v) && v != (IGameView?)hud).Concat(nodes))
        {
            host.AddView(view);
        }

#if DEBUG
        var overlay = new DebugOverlay();
        overlay.Setup(seed, speech as IMicMonitor);
        AddChild(overlay);
        host.AddView(overlay);
        if (dev is not null)
        {
            var auto = new AutoPlayer();
            auto.Setup(dev);
            auto.UseVoice(speech as VoiceSpeechSource, wav);
            AddChild(auto);
            host.AddView(auto);
        }
#endif

        AddControls(host, speech, voice, sfx, music);

        if (settings.KeyboardMode && speech.Available)
        {
            host.Send(at => new StaffCommand(at, StaffCommandId.ToggleKeyboardMode));
        }

        if (settings.Fullscreen)
        {
            StaffHotkeys.ToggleFullscreen();
        }
    }

    // The real source goes into the tree at once: it opens the microphone there and then runs itself.
    private ISpeechSource CreateSpeech(Balance config, Settings settings, bool real, bool fake, IAudioInput? input)
    {
        if (real)
        {
            var source = new VoiceSpeechSource();
            source.Setup(config, settings.MicDevice, input);
            AddChild(source);
            return source;
        }

#if DEBUG
        if (fake)
        {
            return new FakeSpeechSource();
        }
#endif
        return new OfflineSpeechSource();
    }

    // In draw order: map, actors, effects, HUD, full screens, staff.
    private static IGameView[] CreateViews(IMicMonitor? mic, Settings settings)
    {
        var meter = new MicMeter();
        meter.Setup(mic);
        var panel = new MicPanel();
        panel.Setup(mic);
        var notice = new MicNotice();
        notice.Setup(mic);
        panel.DeviceChosen += device => Settings.SaveMicDevice(device);
        return new IGameView[]
        {
            new ArenaView(), new EnemyView(), new SquadView(),
            new ImpactFx { ReducedMotion = settings.ReducedMotion }, new HudView(), meter,
            new AttractView(), new BriefingView { Mic = mic }, new ResultView(), new ReplayView(),
            new InitialsView(), new LeaderboardShowView(), new StaffOverlay(), notice, panel, new LeaderboardWindow { BoardScreen = settings.BoardScreen },
        };
    }

    private void AddViews(IGameView[] views)
    {
        foreach (var view in views)
        {
            var node = (Node)view;
            if (node is Control control)
            {
                UiFactory.FullRect(control);
            }

            AddChild(node);
        }
    }

    private void AddControls(CoreHost host, ISpeechSource speech, VoiceLinePlayer voice, SfxPlayer sfx, MusicPlayer music)
    {
        var input = new PlayerInput();
        input.Setup(host, speech);
        input.TalkingChanged += voice.SetDucked;
        input.TalkingChanged += sfx.SetDucked;
        input.TalkingChanged += music.SetDucked;
        AddChild(input);

        var staff = new StaffHotkeys();
        staff.Setup(host);
        AddChild(staff);

#if DEBUG
        var box = new DevSpeechBox();
        box.Setup(host);
        AddChild(box);
#endif
    }
}

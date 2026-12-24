using System;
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
        var config = new Balance();
        var day = new SystemDayProvider();
        var board = "leaderboard.json";
        ISpeechSource speech = new OfflineSpeechSource();
#if DEBUG
        var dev = DevOptions.Parse();   // the automatic player; it never gets the real board
        if (dev is not null)
        {
            board = dev.Board;
            speech = dev.Voice ? new FakeSpeechSource() : speech;
            settings = new Settings(false, false);
        }
#endif
        var store = new JsonLeaderboardStore(
            ProjectSettings.GlobalizePath("user://" + board), day, config);
        var engine = new SessionEngine(
            config, new SeededRngFactory(), store, day, (ulong)DateTime.UtcNow.Ticks);

        var host = new CoreHost();
        host.Setup(engine, config, store, speech);

        // Child order is draw order: map, actors, HUD, full screens, staff.
        IGameView[] views =
        {
            new ArenaView(), new EnemyView(), new SquadView(), new HudView(),
            new AttractView(), new BriefingView(), new ResultView(), new ReplayView(),
            new InitialsView(), new LeaderboardShowView(), new StaffOverlay(), new LeaderboardWindow(),
        };
        foreach (var view in views)
        {
            var node = (Node)view;
            if (node is Control control)
            {
                UiFactory.FullRect(control);
            }

            AddChild(node);
        }

        var voice = new VoiceLinePlayer();
        var sfx = new SfxPlayer();
        AddChild(voice);
        AddChild(sfx);
        AddChild(host);
        foreach (var view in views)
        {
            host.AddView(view);
        }

        host.AddView(voice);
        host.AddView(sfx);
#if DEBUG
        if (dev is not null)
        {
            var auto = new AutoPlayer();
            auto.Setup(dev);
            AddChild(auto);
            host.AddView(auto);
        }
#endif

        var input = new PlayerInput();
        input.Setup(host, speech);
        input.TalkingChanged += sfx.SetDucked;
        AddChild(input);

        var staff = new StaffHotkeys();
        staff.Setup(host);
        AddChild(staff);

#if DEBUG
        var box = new DevSpeechBox();
        box.Setup(host);
        AddChild(box);
#endif

        if (settings.KeyboardMode && speech.Available)
        {
            host.Send(at => new StaffCommand(at, StaffCommandId.ToggleKeyboardMode));
        }

        if (settings.Fullscreen)
        {
            StaffHotkeys.ToggleFullscreen();
        }
    }
}

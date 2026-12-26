using System.Diagnostics;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Playback;
using IGL.Game.Speech.Engine;
using Xunit.Abstractions;

namespace IGL.Voice.Tests;

public class PlaybackTests
{
    private const double Dt = 1.0 / 60;
    private static readonly Balance Cfg = new();
    private readonly ITestOutputHelper _output;

    public PlaybackTests(ITestOutputHelper output) => _output = output;

    private sealed class Store : ILeaderboardStore
    {
        public LeaderboardData Load() => new();
        public void Save(LeaderboardData data) { }
    }

    private sealed class Day : IDayProvider
    {
        public DateOnly Today => new(2026, 12, 25);
    }

    // Plays one real session; calls every reveal unless silent. Stops when until() says so.
    private sealed class Game
    {
        private readonly SessionEngine _engine = new(Cfg, new SeededRngFactory(), new Store(), new Day(), 7);
        private readonly List<InputEvent> _inputs = new();
        public readonly PlaybackFeed Feed;
        public SessionView View = null!;
        public IReadOnlyList<GameEvent> Events = Array.Empty<GameEvent>();
        public bool Silent;
        public bool VoicePlaying;
        public int ReplayEnds;

        public Game(Func<double, bool>? hasClip = null)
        {
            Feed = new PlaybackFeed(new ArenaGraph(), Cfg, hasClip);
            Tick();
            _inputs.Add(new StaffCommand(View.Now, StaffCommandId.ToggleKeyboardMode));
            Tick();
        }

        public void Press() => _inputs.Add(new ButtonPressed(View.Now));

        public void Tick()
        {
            Events = _engine.Tick(Dt, _inputs.ToArray());
            _inputs.Clear();
            View = _engine.Snapshot();
            Feed.Step(Events, View, VoicePlaying);
            if (Feed.ReplayEnded)
            {
                ReplayEnds++;
                _inputs.Add(new ReplayFinished(View.Now));   // as Playback/StageFeed does
            }
            foreach (var e in Events.OfType<RevealShown>())
            {
                if (!Silent)
                {
                    _inputs.Add(new KeyboardCall(View.Now, e.Reveal.Source.Zone, e.Reveal.Source.Count, null));
                }
            }
        }

        public void Until(Phase phase)
        {
            for (int i = 0; View.Phase != phase; i++)
            {
                Assert.True(i < 60 * 200, $"never reached {phase}, at {View.Phase}");
                if (Silent && i % 600 == 0 && View.Phase != Phase.Attract)
                {
                    Press();
                }

                Tick();
            }
        }

        public void Start()
        {
            Press();
            Tick();
        }
    }

    [Fact]
    public void Ring_keeps_only_the_newest_and_finds_by_time()
    {
        var ring = new SnapshotRing<int>(3);
        for (int i = 1; i <= 5; i++)
        {
            ring.Add(i, i);
        }

        Assert.Equal(3, ring.Count);
        Assert.Equal(3, ring[0].Item);
        Assert.Equal(-1, ring.LastAt(2.9));
        Assert.Equal(1, ring.LastAt(4.5));
        Assert.Equal(2, ring.LastAt(99));
        ring.Clear();
        Assert.Equal(0, ring.Count);
    }

    [Fact]
    public void A_session_is_recorded_at_20_Hz_and_replays_the_best_call()
    {
        var game = new Game();
        game.Start();
        game.Until(Phase.Result);
        var frames = game.Feed.Recorder.Frames;
        double span = frames[frames.Count - 1].At - frames[0].At;
        Assert.InRange(frames.Count / span, 19, 24);
        Assert.True(frames.Count < frames.Capacity);
        var best = game.View.Result!.BestCall!;

        game.Until(Phase.Replay);

        Assert.Equal(FeedSource.Replay, game.Feed.Source);
        var window = ReplayWindow.Choose(best, game.Feed.Recorder)!;
        Assert.InRange(best.OnsetAt - window.From, 0, 2.001);
        Assert.InRange(window.To - best.OnsetAt, 0, 4.001);
        Assert.False(window.TeamVoices);
        double? clip = null;
        bool called = false;
        int ticks = 0;
        while (game.View.Phase == Phase.Replay)
        {
            clip ??= game.Feed.PlayClipOnset;
            called |= game.Feed.HudEvents.OfType<CallScored>().Any(c => c.Record.OnsetAt == best.OnsetAt);
            Assert.Empty(game.Feed.Announce);
            if (clip is not null && ticks == 0)
            {
                ticks = 1;
                Assert.InRange(game.Feed.StageView.Now, best.OnsetAt - 0.1, best.OnsetAt + 0.1);
            }

            game.Tick();
        }

        Assert.Equal(best.OnsetAt, clip);
        Assert.True(called);
        Assert.Equal(FeedSource.Live, game.Feed.Source);
    }

    [Fact]
    public void Without_a_call_the_best_fight_is_replayed_with_a_teammate_line()
    {
        var game = new Game { Silent = true };
        game.Start();
        game.Until(Phase.Replay);
        Assert.Null(game.View.Result!.BestCall);
        Assert.True(ReplayWindow.Choose(null, game.Feed.Recorder)!.TeamVoices);
        var heard = new List<GameEvent>();
        while (game.View.Phase == Phase.Replay)
        {
            heard.AddRange(game.Feed.Announce);
            Assert.All(game.Feed.Announce, line => Assert.Contains(line, game.Feed.HudEvents));
            game.Tick();
        }

        Assert.Contains(heard, e => e is VoiceLineRequested);
    }

    // The same session twice over: once for a call that was typed, once for one whose recording is gone.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_best_call_with_no_recording_is_replayed_with_teammate_voices(bool wasSpoken)
    {
        var buffer = new ReplayAudioBuffer(Cfg.ReplayBufferSeconds);
        var clips = new ReplayClips(buffer);
        var game = new Game(clips.Has);
        game.Start();
        game.Until(Phase.Result);
        var best = game.View.Result!.BestCall!;
        if (wasSpoken)
        {
            clips.Link(best.OnsetAt, 1); // linked, but the buffer no longer holds it
        }

        game.Until(Phase.Replay);
        Assert.True(ReplayWindow.Choose(best, game.Feed.Recorder, clips.Has)!.TeamVoices);
        var heard = new List<GameEvent>();
        while (game.View.Phase == Phase.Replay)
        {
            Assert.Null(game.Feed.PlayClipOnset);
            heard.AddRange(game.Feed.Announce);
            game.Tick();
        }

        Assert.Contains(heard, e => e is VoiceLineRequested);
    }

    [Fact]
    public void Only_a_linked_recording_with_sound_counts_as_a_clip()
    {
        var buffer = new ReplayAudioBuffer(Cfg.ReplayBufferSeconds);
        var clips = new ReplayClips(buffer);
        buffer.Open(1);
        buffer.Append(VadSignal.At(-12, 16000));
        buffer.Open(2);
        buffer.Append(new short[16000]);
        buffer.Close();
        clips.Link(3.5, 1);
        clips.Link(4.5, 2);

        Assert.True(clips.Has(3.5));
        Assert.False(clips.Has(4.5)); // silence
        Assert.False(clips.Has(9.0)); // typed: never linked
        clips.Clear();
        Assert.False(clips.Has(3.5));
    }

    [Fact]
    public void With_no_recording_Core_is_told_once_when_the_replay_window_has_ended()
    {
        var game = new Game(_ => false);
        game.Start();
        game.Until(Phase.Result);
        var best = game.View.Result!.BestCall!;
        game.Until(Phase.Replay);
        var window = ReplayWindow.Choose(best, game.Feed.Recorder, _ => false)!;
        double entered = game.View.Now, told = 0;
        while (game.View.Phase == Phase.Replay)
        {
            game.Tick();
            if (game.Feed.ReplayEnded)
            {
                told = game.View.Now;
                Assert.InRange(game.Feed.StageView.Now, window.To - 0.1, window.To + Dt);
            }
        }

        Assert.Equal(1, game.ReplayEnds);
        Assert.InRange(told - entered, window.To - window.From - 0.1, window.To - window.From + 0.1);
        double expected = Math.Clamp(told - entered + Cfg.ReplayTailSeconds, Cfg.ReplayMinSeconds, Cfg.ReplayMaxSeconds);
        Assert.InRange(game.View.Now - entered, expected - 0.1, expected + 0.1);
    }

    [Fact]
    public void Core_is_told_when_the_recording_ends_not_when_the_window_does()
    {
        const double clip = 1.2;
        var game = new Game();
        game.Start();
        game.Until(Phase.Replay);
        double? started = null, told = null;
        while (game.View.Phase == Phase.Replay)
        {
            game.Tick();
            started ??= game.Feed.PlayClipOnset is null ? null : game.View.Now;
            game.VoicePlaying = started is { } from && game.View.Now - from < clip;
            told ??= game.Feed.ReplayEnded ? game.View.Now : null;
        }

        Assert.Equal(1, game.ReplayEnds);
        Assert.InRange(told!.Value - started!.Value, clip - Dt, clip + (3 * Dt));
    }

    [Fact]
    public void The_end_is_not_told_while_the_recording_is_still_heard()
    {
        var game = new Game();
        game.Start();
        game.Until(Phase.Replay);
        game.VoicePlaying = true;
        game.Until(Phase.LeaderboardShow);
        Assert.Equal(0, game.ReplayEnds);
    }

    [Fact]
    public void Session_reset_empties_the_recording()
    {
        var game = new Game();
        game.Start();
        game.Until(Phase.RoundLive);
        Assert.True(game.Feed.Recorder.Frames.Count > 0);
        game.Until(Phase.Attract);
        Assert.Equal(0, game.Feed.Recorder.Frames.Count);
        Assert.Equal(0, game.Feed.Recorder.Events.Count);
    }

    [Fact]
    public void The_demo_runs_in_attract_loops_and_stops_on_the_button_leaving_a_clean_board()
    {
        var game = new Game();
        var lines = new HashSet<string>();
        bool moved = false, resolved = false;
        for (int i = 0; i < 60 * 25; i++)
        {
            game.Tick();
            Assert.Equal(FeedSource.Demo, game.Feed.Source);
            lines.UnionWith(game.Feed.Announce.OfType<VoiceLineRequested>().Select(l => l.LineId));
            moved |= game.Feed.StageEvents.OfType<SquadPlanChanged>().Any();
            resolved |= game.Feed.StageEvents.OfType<FightResolved>().Any();
            Assert.Empty(game.Feed.HudEvents);
            Assert.Same(game.View, game.Feed.HudView);
        }

        Assert.True(moved && resolved);
        Assert.Superset(new HashSet<string> { "VC_TWO_A_LONG", "VC_ROTATE_A", "VC_THREE_VENT", "VC_ROTATE_B" }, lines);
        Assert.Equal(0, game.Feed.Recorder.Frames.Count);

        game.Start();

        Assert.Equal(FeedSource.Live, game.Feed.Source);
        Assert.Empty(game.Feed.Announce);
        Assert.IsType<ResetCompleted>(game.Feed.StageEvents[0]);
        Assert.Same(game.View, game.Feed.StageView);
    }

    [Fact]
    public void Every_demo_line_exists_and_is_the_commanders()
    {
        for (int i = 0; i < DemoTimeline.Count; i++)
        {
            var events = DemoTimeline.Build(i, new ArenaGraph(), Cfg).Events;
            for (int n = 0; n < events.Count; n++)
            {
                if (events[n].Item is VoiceLineRequested line)
                {
                    Assert.Contains(VoiceLines.All, l => l.Id == line.LineId && l.Speaker == line.Speaker);
                }
            }
        }
    }

    [Fact]
    public void Recording_is_cheap()
    {
        var game = new Game();
        game.Start();
        var views = new List<(IReadOnlyList<GameEvent>, SessionView)>();
        while (game.View.Phase != Phase.Result)
        {
            game.Tick();
            views.Add((game.Events, game.View));
        }

        var recorder = new MatchRecorder();
        var watch = Stopwatch.StartNew();
        foreach (var (events, view) in views)
        {
            recorder.Record(events, view);
        }

        watch.Stop();
        int frames = recorder.Frames.Count;
        recorder.Clear();

        // What the recording holds: the difference made by dropping it after a real session.
        var played = new Game();
        played.Start();
        played.Until(Phase.Result);
        var kept = played.Feed.Recorder;
        string held = $"frames={kept.Frames.Count} events={kept.Events.Count}";
        long with = GC.GetTotalMemory(true);
        kept.Clear();
        long bytes = with - GC.GetTotalMemory(true);
        _output.WriteLine($"{held} retained={bytes / 1024} KiB ticks={views.Count} " +
                          $"perTick={watch.Elapsed.TotalMilliseconds * 1000 / views.Count:F3} us");
        Assert.True(frames > 0);
        Assert.InRange(bytes, 1, 8 * 1024 * 1024);
        GC.KeepAlive(played);
    }
}

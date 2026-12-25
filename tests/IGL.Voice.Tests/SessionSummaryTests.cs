using System.Text.Json;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Boot;

namespace IGL.Voice.Tests;

public class SessionSummaryTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 20, 14, 3, 11, TimeSpan.FromHours(5.5));

    private readonly SessionSummary _summary = new(() => Start);

    private static JsonElement Parse(string? line)
    {
        Assert.NotNull(line);
        Assert.DoesNotContain('\n', line);
        return JsonDocument.Parse(line).RootElement;
    }

    private static SessionView View(double now, Phase phase, int total = 0, bool keyboard = false) => new(
        now, phase, null, 0, keyboard, null, [], [], new ScoreSheet { Total = total }, 0, null, null, [], null);

    private string? Send(params GameEvent[] events)
    {
        string? line = null;
        foreach (var e in events)
        {
            line = _summary.Observe(e) ?? line;
        }

        return line;
    }

    private static UtteranceHeard Heard(bool unrecognised) =>
        new(5, new ParsedUtterance(null, null, null, "secret words", 0.9f, unrecognised));

    private static CallScored Scored(double reaction, CallVerdict verdict) =>
        new(6, new CallRecord(0, 5, reaction, ZoneId.A_SITE, null, verdict, 0));

    [Fact]
    public void FinishedPlayIsOneLineWrittenOnce()
    {
        Send(new PhaseChanged(10, Phase.Attract, Phase.Calibrate),
             Heard(false), Heard(false), Heard(true),
             Scored(0.8, CallVerdict.Correct), Scored(1.2, CallVerdict.Adjacent), Scored(9, CallVerdict.Wrong),
             new RoundEnded(30, 0, true, 100), new RoundEnded(50, 1, false, 0),
             new SessionResult(90, new ScoreSheet { Total = 450 }, "title", null));
        var line = Send(new PhaseChanged(102.25, Phase.LeaderboardShow, Phase.Reset));

        var json = Parse(line);
        Assert.Equal(1, json.GetProperty("schema").GetInt32());
        Assert.Equal("2027-01-20T14:03:11+05:30", json.GetProperty("time").GetString());
        Assert.Equal(450, json.GetProperty("score").GetInt32());
        Assert.Equal(1, json.GetProperty("roundsWon").GetInt32());
        Assert.Equal("[true,false]", json.GetProperty("roundWins").GetRawText());
        Assert.Equal("voice", json.GetProperty("mode").GetString());
        Assert.Equal(92.3, json.GetProperty("durationSec").GetDouble());
        Assert.Equal(3, json.GetProperty("heard").GetInt32());
        Assert.Equal(67, json.GetProperty("recognisedPct").GetInt32());
        Assert.Equal(1000, json.GetProperty("avgReactionMs").GetInt32());
        Assert.True(json.GetProperty("finished").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("abandonedIn").ValueKind);
        Assert.DoesNotContain("secret", line);

        Assert.Null(Send(new PhaseChanged(0, Phase.Reset, Phase.Attract), new ResetCompleted(0)));
        Assert.Null(_summary.Close());
    }

    [Fact]
    public void AssumedOnsetsAreCountedForThisPlayOnly()
    {
        var total = 3;
        _summary.AssumedOnsets = () => total;
        Send(new PhaseChanged(10, Phase.Attract, Phase.Calibrate));
        total = 5;

        Assert.Equal(2, Parse(_summary.Close()).GetProperty("onsetAssumed").GetInt32());
    }

    [Fact]
    public void NothingHeardGivesNullNotZero()
    {
        Send(new PhaseChanged(1, Phase.Attract, Phase.Calibrate));

        var json = Parse(_summary.Close());

        Assert.Equal(JsonValueKind.Null, json.GetProperty("recognisedPct").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("avgReactionMs").ValueKind);
    }

    [Fact]
    public void StaffResetIsAbandonedInThePhaseItInterrupted()
    {
        Send(new PhaseChanged(100, Phase.Attract, Phase.Calibrate), new PhaseChanged(103, Phase.Calibrate, Phase.RoundLive));
        _summary.Observe(View(120, Phase.RoundLive, total: -50, keyboard: true));

        // The reset's own events are stamped on the new clock.
        var json = Parse(Send(new PhaseChanged(0, Phase.RoundLive, Phase.Attract), new ResetCompleted(0)));

        Assert.False(json.GetProperty("finished").GetBoolean());
        Assert.Equal("RoundLive", json.GetProperty("abandonedIn").GetString());
        Assert.Equal(20, json.GetProperty("durationSec").GetDouble());
        Assert.Equal("keyboard", json.GetProperty("mode").GetString());
        Assert.Equal(0, json.GetProperty("score").GetInt32());
    }

    [Fact]
    public void AttractAloneWritesNothing()
    {
        _summary.Observe(View(5, Phase.Attract));

        Assert.Null(Send(new VoiceLineRequested(6, "x", "y"), new ResetCompleted(0)));
        Assert.Null(_summary.Close());
    }

    [Fact]
    public void RealEnginePlaysAreLoggedOnceEach()
    {
        var engine = new SessionEngine(new Balance(), new SeededRngFactory(), new MemoryStore(), new FixedDay(), 1);
        var lines = new List<string>();
        void Tick(params IGL.Core.Session.InputEvent[] inputs)
        {
            foreach (var e in engine.Tick(0.5, inputs))
            {
                if (_summary.Observe(e) is { } line)
                {
                    lines.Add(line);
                }
            }

            _summary.Observe(engine.Snapshot());
        }

        // Walk-away: nobody touches anything after the first press.
        Tick(new ButtonPressed(0));
        for (int i = 0; i < 400; i++)
        {
            Tick();
        }

        // Staff reset in the middle.
        Tick(new ButtonPressed(engine.Snapshot().Now));
        Tick(new StaffCommand(engine.Snapshot().Now, StaffCommandId.Reset));

        // Forced reset, as after a core error.
        Tick(new ButtonPressed(engine.Snapshot().Now));
        engine.ForceReset("test");
        Tick();
        Tick();

        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.False(Parse(l).GetProperty("finished").GetBoolean()));
        Assert.All(lines, l => Assert.NotEqual("Reset", Parse(l).GetProperty("abandonedIn").GetString()));
        Assert.True(Parse(lines[0]).GetProperty("durationSec").GetDouble() > 30);
    }

    private sealed class MemoryStore : ILeaderboardStore
    {
        private readonly LeaderboardData _data = new();

        public LeaderboardData Load() => _data;

        public void Save(LeaderboardData data)
        {
        }
    }

    private sealed class FixedDay : IDayProvider
    {
        public DateOnly Today => new(2027, 1, 20);
    }
}

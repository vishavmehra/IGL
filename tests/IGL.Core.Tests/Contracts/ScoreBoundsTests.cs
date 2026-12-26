using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Tests.Session;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Contracts;

/// <summary>
/// Protected contract (testing.md 2): no script or input scores above the theoretical maximum or produces
/// NaN. The limits here are worked out from Balance alone, so an engine bug cannot move them.
/// </summary>
public sealed class ScoreBoundsTests
{
    private static readonly Balance Cfg = new();

    [Fact]
    public void Ten_thousand_random_scripts_and_players_stay_inside_the_limits()
    {
        var arena = new ArenaGraph();
        var zones = Enum.GetValues<ZoneId>();
        var orders = Enum.GetValues<OrderId>();
        for (int seed = 0; seed < 10_000; seed++)
        {
            var random = new Random(seed);
            var rng = new SeededRng((ulong)seed);
            var sheet = new ScoreSheet();
            var scripts = new List<RoundScript>();
            var sites = new List<ZoneId>();
            double accuracy = random.NextDouble();           // some players are near perfect
            for (int round = 0; round < Cfg.RoundCount; round++)
            {
                double skill = random.NextDouble();
                var levers = new DirectorParams(
                    Cfg.RevealWindowMax - skill * (Cfg.RevealWindowMax - Cfg.RevealWindowMin),
                    Cfg.GapMax - skill * (Cfg.GapMax - Cfg.GapMin),
                    1 + random.Next(Cfg.MaxSilhouettesPerReveal),
                    random.NextDouble());
                RoundScript script = RoundGenerator.Generate(round, levers, rng, arena, sites, Cfg);
                scripts.Add(script);
                sites.Add(script.HitSite);
                var reveals = script.Reveals.Select((r, i) => new RevealInstance(r, i, r.At, false)).ToList();

                foreach (RevealEvent reveal in script.Reveals)
                {
                    for (int shout = random.Next(3); shout >= 0; shout--)
                    {
                        bool right = random.NextDouble() < accuracy;
                        var said = new ParsedUtterance(
                            right ? reveal.Count : random.Next(-1, 7),
                            right ? reveal.Zone : zones[random.Next(zones.Length)], null, "", 1f, false);
                        double onset = reveal.At + (right ? 0 : random.NextDouble() * 6 - 1);
                        CallRecord record = ScoreModel.ScoreCall(said, onset, reveals, arena, Cfg);
                        if (record.Verdict != CallVerdict.NoTarget)
                        {
                            int hit = reveals.FindIndex(r => r.Id == record.RevealId);
                            reveals[hit] = reveals[hit] with { Called = true };
                        }

                        Assert.False(double.IsNaN(record.ReactionSec), $"seed {seed}");
                        ScoreModel.ApplyCall(sheet, record, Cfg);
                    }
                }

                double orderAt = random.NextDouble() * script.HitAt;
                ScoreModel.ApplyOrder(sheet, ScoreModel.ScoreOrder(
                    orders[random.Next(orders.Length)], orderAt, script.HitSite, script.HitAt, Cfg));
                if (script.Reveals.Any(r => r.Friendly) && random.Next(2) == 0)
                {
                    ScoreModel.ApplyReadFake(sheet, Cfg);
                }

                if (script.Reveals.Any(r => !r.Friendly && r.Zone == ZoneId.MID) && random.Next(2) == 0)
                {
                    ScoreModel.ApplyPushMid(sheet, Cfg);
                }

                if (random.Next(2) == 0)
                {
                    ScoreModel.ApplyRoundWin(sheet, Cfg);
                }
            }

            Assert.True(sheet.Total <= Best(scripts), $"seed {seed}: {sheet.Total} > {Best(scripts)}");
            Assert.True(sheet.Total >= Worst(scripts), $"seed {seed}: {sheet.Total} < {Worst(scripts)}");
            Assert.False(double.IsNaN(sheet.FastestReaction), $"seed {seed}");
            Assert.Equal(Best(scripts), ScoreModel.TheoreticalMax(scripts, Cfg));
        }
    }

    /// <summary>Also proves the limit is tight: a looser one could hide double scoring.</summary>
    [Fact]
    public void A_perfect_player_reaches_the_maximum_and_never_passes_it()
    {
        int reached = 0;
        for (int seed = 0; seed < 40; seed++)
        {
            var (rig, scripts) = PlayToResult((ulong)seed, new AlwaysWinFactory(), PerfectInputs);
            int total = rig.View.Result!.Total;

            Assert.True(total <= Best(scripts), $"seed {seed}: {total} > {Best(scripts)}");
            reached += total == Best(scripts) ? 1 : 0;
        }

        Assert.True(reached > 20, $"only {reached} of 40 perfect sessions reached the maximum");
    }

    [Fact]
    public void Random_players_in_the_engine_stay_inside_the_limits()
    {
        for (int seed = 0; seed < 80; seed++)
        {
            var random = new Random(seed);
            var (rig, scripts) = PlayToResult((ulong)seed, new SeededRngFactory(), r => Noise(r, random));
            ResultSummary result = rig.View.Result!;

            Assert.True(rig.View.Score.Total <= Best(scripts), $"seed {seed}: {rig.View.Score.Total}");
            Assert.True(rig.View.Score.Total >= Worst(scripts), $"seed {seed}: {rig.View.Score.Total}");
            Assert.Equal(Math.Max(0, rig.View.Score.Total), result.Total);
            Assert.InRange(result.AccuracyPct, 0, 100);
        }
    }

    private static (Rig, List<RoundScript>) PlayToResult(
        ulong seed, IRngFactory rng, Func<Rig, InputEvent[]> player)
    {
        var rig = new Rig(rng: rng, seed: seed);
        rig.DriveTo(Phase.RoundLive);
        var scripts = new List<RoundScript>();
        while (rig.Phase != Phase.Result)
        {
            RoundScript current = rig.State.CurrentRound!;
            if (scripts.Count == 0 || scripts[^1] != current)
            {
                scripts.Add(current);
            }

            Assert.True(rig.Now < Cfg.MaxSessionSeconds, $"seed {seed}: no result");
            rig.Tick(0.1, player(rig));
        }

        Assert.Equal(Cfg.RoundCount, scripts.Count);
        return (rig, scripts);
    }

    private static InputEvent[] PerfectInputs(Rig rig)
    {
        var state = rig.State;
        if (rig.Phase != Phase.RoundLive)
        {
            return Array.Empty<InputEvent>();
        }

        var inputs = new List<InputEvent>();
        string rotate = state.CurrentRound!.HitSite == ZoneId.A_SITE ? "rotate a" : "rotate b";
        foreach (RevealView reveal in rig.View.Reveals)
        {
            var source = state.Reveals.Single(r => r.Id == reveal.Id);
            if (source.Called)
            {
                continue;
            }

            if (!reveal.Friendly)
            {
                inputs.Add(new SpeechFinal(rig.Now, source.ShownAt,
                    $"{Number(reveal.Count)} {Rig.Words(reveal.Zone)}", 0.9f));
                if (reveal.Zone == ZoneId.MID && !state.PushMidAwarded)
                {
                    inputs.Add(new SpeechFinal(rig.Now, rig.Now, "push mid", 0.9f));
                }
            }
            else if (!state.ReadFakeAwarded)
            {
                inputs.Add(new SpeechFinal(rig.Now, rig.Now, "hold", 0.9f));
            }
        }

        // Re-given after a hold so that the rotate is still the order in effect at the hit.
        if (state.RoundOrder?.ToString() is not ("ROTATE_A" or "ROTATE_B")
            && !rig.View.Reveals.Any(r => r.Friendly && !state.ReadFakeAwarded))
        {
            inputs.Add(new SpeechFinal(rig.Now, rig.Now, rotate, 0.9f));
        }

        return inputs.ToArray();
    }

    private static InputEvent[] Noise(Rig rig, Random random)
    {
        if (random.Next(5) != 0)
        {
            return new InputEvent[] { new ButtonReleased(rig.Now) };
        }

        var zones = Enum.GetValues<ZoneId>();
        string words = random.Next(4) == 0
            ? new[] { "rotate a", "rotate b", "hold", "push mid", "fall back" }[random.Next(5)]
            : $"{Number(1 + random.Next(5))} {Rig.Words(zones[random.Next(zones.Length)])}";
        return new InputEvent[] { new SpeechFinal(rig.Now, rig.Now - random.NextDouble(), words, 0.9f) };
    }

    private static string Number(int count) => new[] { "one", "two", "three", "four", "five" }[count - 1];

    private static int Best(IReadOnlyList<RoundScript> scripts)
    {
        int enemies = scripts.Sum(s => s.Reveals.Count(r => !r.Friendly));
        int calls = enemies * (Cfg.PtsZoneCorrect + Cfg.PtsCountCorrect + Cfg.SpeedBonusMax);
        int streak = Enumerable.Range(0, enemies).Sum(i => Math.Min(Cfg.StreakStep * i, Cfg.StreakCap));
        int rounds = scripts.Sum(s => Cfg.PtsOrderOnTime + Cfg.PtsRoundWin
                                      + (s.Reveals.Any(r => r.Friendly) ? Cfg.PtsReadFake : 0)
                                      + (s.Reveals.Any(r => !r.Friendly && r.Zone == ZoneId.MID) ? Cfg.PtsPushMid : 0));
        return calls + streak + rounds;
    }

    private static int Worst(IReadOnlyList<RoundScript> scripts)
    {
        // Each reveal can be matched once, so it can cost at most its dearest mistake.
        int mistake = Math.Min(Cfg.PtsZoneWrong + Cfg.PtsCountWrong, Cfg.PtsFriendlyFire);
        return scripts.Sum(s => s.Reveals.Count * mistake + Cfg.PtsOrderWrong);
    }

    /// <summary>Wins every fight while rounds are still generated from the real seeded stream.</summary>
    private sealed class AlwaysWinFactory : IRngFactory
    {
        public IRng Create(ulong seed) => new AlwaysWin(new SeededRng(seed));

        private sealed class AlwaysWin(IRng real) : IRng
        {
            public double NextDouble() => 0;

            public int Next(int max) => real.Next(max);

            public IRng Fork(ulong salt) => real.Fork(salt);
        }
    }
}

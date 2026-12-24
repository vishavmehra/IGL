using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Tests.Helpers;

namespace IGL.Core.Tests.Sim;

/// <summary>What one simulated session produced.</summary>
internal sealed record SessionOutcome(
    bool Finished, int Score, int ScoreMax, string Title, IReadOnlyList<bool> Wins, double Length,
    int SpamLockouts, double ShortestRotationTime);

/// <summary>All sessions of one bot, with the numbers balance.md section 4 asks about.</summary>
internal sealed record BotRun(BotProfile Bot, IReadOnlyList<SessionOutcome> Sessions)
{
    public double Score(double quantile) => Quantile(Sessions.Select(s => (double)s.Score), quantile);

    public double Length(double quantile) => Quantile(Sessions.Select(s => s.Length), quantile);

    public double RoundWinRate(int round) => Sessions.Average(s => s.Wins[round] ? 1.0 : 0.0);

    public double AnyRoundWinRate => Sessions.SelectMany(s => s.Wins).Average(w => w ? 1.0 : 0.0);

    public double TitleShare(string title) => Sessions.Average(s => s.Title == title ? 1.0 : 0.0);

    public string Report()
    {
        string titles = string.Join(", ", Sessions.GroupBy(s => s.Title).OrderByDescending(g => g.Count())
            .Select(g => FormattableString.Invariant($"{g.Key} {100.0 * g.Count() / Sessions.Count:F1}%")));
        return FormattableString.Invariant(
            $"{Bot.Name} n={Sessions.Count}: score p10/median/p90 {Score(0.1)}/{Score(0.5)}/{Score(0.9)}; ") +
            FormattableString.Invariant(
            $"wins R1/R2/R3 {RoundWinRate(0):P1}/{RoundWinRate(1):P1}/{RoundWinRate(2):P1}; ") +
            FormattableString.Invariant(
            $"length p50/p99 {Length(0.5):F1}/{Length(0.99):F1} s; spam lockouts {Sessions.Sum(s => s.SpamLockouts)}; ") +
            titles;
    }

    private static double Quantile(IEnumerable<double> values, double q)
    {
        double[] sorted = values.OrderBy(v => v).ToArray();
        double at = q * (sorted.Length - 1);
        int low = (int)at;
        int high = Math.Min(low + 1, sorted.Length - 1);
        return sorted[low] + ((sorted[high] - sorted[low]) * (at - low));
    }
}

/// <summary>Plays bots through the public engine interface. Session i always uses seed i.</summary>
internal static class BotSim
{
    private const double Step = 0.1;       // speech onsets are stamped exactly, so only screens are quantised
    private const int Threads = 4;         // shared machine

    public static BotRun Run(BotProfile bot, int sessions, Balance? cfg = null)
    {
        var outcomes = new SessionOutcome[sessions];
        Parallel.For(0, sessions, new ParallelOptions { MaxDegreeOfParallelism = Threads },
            i => outcomes[i] = Play(bot, cfg ?? new Balance(), (ulong)i + 1));
        return new BotRun(bot, outcomes);
    }

    private static SessionOutcome Play(BotProfile profile, Balance cfg, ulong seed)
    {
        var engine = new SessionEngine(cfg, new SeededRngFactory(), new InMemoryStore(), new FixedDayProvider(),
                                       SeededRng.Mix(seed));
        var player = new BotPlayer(profile, new SeededRng(SeededRng.Mix(seed ^ 0xB07UL)));
        Func<double?> hitIn = () => engine.Snapshot().HitIn;

        var wins = new List<bool>();
        var rounds = new List<List<RevealEvent>>();
        SessionResult? result = null;
        double now = 0, lastEnemyAt = 0, shortest = double.MaxValue;
        int lockouts = 0;

        while (now < cfg.MaxSessionSeconds + 10)
        {
            IReadOnlyList<InputEvent> inputs = player.Act(now, hitIn);
            IReadOnlyList<GameEvent> events = engine.Tick(Step, inputs);
            now += Step;
            foreach (GameEvent e in events)
            {
                player.See(e);
                switch (e)
                {
                    case PhaseChanged { To: Phase.RoundIntro }:
                        rounds.Add(new List<RevealEvent>());
                        break;
                    case RevealShown shown:
                        rounds[^1].Add(shown.Reveal.Source);
                        if (!shown.Reveal.Source.Friendly)
                        {
                            lastEnemyAt = shown.Reveal.ShownAt;
                        }

                        break;
                    case FightResolved fight:
                        shortest = Math.Min(shortest, fight.At - lastEnemyAt);
                        break;
                    case RoundEnded ended:
                        wins.Add(ended.Won);
                        break;
                    case SessionResult r:
                        result = r;
                        break;
                    case HintRequested { HintId: var id } when id == Strings.UiSpam:
                        lockouts++;
                        break;
                    case ResetCompleted:
                        return Outcome(true);
                }
            }
        }

        return Outcome(false);

        SessionOutcome Outcome(bool reset)
        {
            RoundScript[] scripts = rounds
                .Select((reveals, i) => new RoundScript(i, reveals, default, 0, 0, 0)).ToArray();
            int score = Math.Max(0, result?.Score.Total ?? 0);
            return new SessionOutcome(
                reset && result is not null && wins.Count == cfg.RoundCount, score,
                ScoreModel.TheoreticalMax(scripts, cfg), result?.Title ?? "", wins, now, lockouts, shortest);
        }
    }
}

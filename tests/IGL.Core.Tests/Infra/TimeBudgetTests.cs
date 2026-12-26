using System.Diagnostics;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Voice;
using Xunit.Abstractions;

namespace IGL.Core.Tests.Infra;

/// <summary>
/// docs/performance.md 1.4. The limit is five times the budget and the fastest of several batches is judged,
/// so a busy PC does not fail the run but code that became slow by an order of magnitude does.
/// </summary>
public sealed class TimeBudgetTests
{
    private const int Batches = 8;
    private const double Slack = 5;
    private static readonly Balance Cfg = new();
    private static readonly ArenaGraph Arena = new();
    private readonly ITestOutputHelper _output;

    public TimeBudgetTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Parser_PerUtterance_FitsTheBudget()
    {
        string[] said = { "two b main", "rotate a", "enemy a long three and fall back", "banana", "on a", "" };

        Check("parser", budgetMs: 1, perBatch: 200, i => CallParser.Parse(said[i % said.Length], 0.9f, Cfg));
    }

    [Fact]
    public void RoundGeneration_FitsTheBudget()
    {
        var rng = new SeededRng(1);
        DirectorState state = DirectorState.Initial(Cfg) with { SkillEstimate = 1 };

        Check("round generation", budgetMs: 2, perBatch: 100, i =>
        {
            int round = i % Cfg.RoundCount;
            RoundGenerator.Generate(round, Director.Params(state, round, Cfg), rng, Arena,
                                    Array.Empty<ZoneId>(), Cfg);
        });
    }

    [Fact]
    public void FightResolution_FitsTheBudget()
    {
        var rng = new SeededRng(1);
        var input = new FightInput(ZoneId.A_SITE, 20, 3, new[] { 5.0, 6.0, 7.0, 25.0 }, 10.0, 2, 1, 0.2, 1);

        Check("fight", budgetMs: 0.1, perBatch: 1000, _ => FightModel.Resolve(input, rng, Cfg));
    }

    private void Check(string name, double budgetMs, int perBatch, Action<int> work)
    {
        work(0);                                    // the first call pays for compiling, not for the game
        double best = double.MaxValue;
        for (int batch = 0; batch < Batches; batch++)
        {
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < perBatch; i++)
            {
                work(i);
            }

            best = Math.Min(best, clock.Elapsed.TotalMilliseconds / perBatch);
        }

        _output.WriteLine($"{name}: {best:F5} ms each, budget {budgetMs} ms");
        Assert.True(best <= budgetMs * Slack, $"{name} took {best:F4} ms, budget {budgetMs} ms");
    }
}

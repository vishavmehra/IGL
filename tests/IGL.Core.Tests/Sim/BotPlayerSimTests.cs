using IGL.Core.Config;
using Xunit.Abstractions;

namespace IGL.Core.Tests.Sim;

/// <summary>Runs every bot once and shares the results between the target tests.</summary>
public sealed class BotRuns
{
    /// <summary>
    /// The targets name 10,000 sessions, which takes minutes on a shared machine. 2,000 keeps a normal run
    /// short (95% error about 2 points on a rate, 25 on a median). Set IGL_SIM_SESSIONS=10000 for the full run.
    /// </summary>
    public static int Sessions { get; } =
        int.TryParse(Environment.GetEnvironmentVariable("IGL_SIM_SESSIONS"), out int n) && n > 0 ? n : 2_000;

    private readonly Dictionary<string, Lazy<BotRun>> _runs = new[]
    {
        BotProfile.Silent, BotProfile.Novice, BotProfile.Average, BotProfile.Gamer, BotProfile.Expert,
        BotProfile.Spammer, BotProfile.Retreater, BotProfile.PushMidSpammer,
    }.ToDictionary(b => b.Name, b => new Lazy<BotRun>(() => BotSim.Run(b, Sessions)));

    internal BotRun this[string name] => _runs[name].Value;

    internal IEnumerable<BotRun> All => _runs.Values.Select(r => r.Value);
}

/// <summary>docs/balance.md section 4, one test per row.</summary>
public sealed class BotPlayerSimTests : IClassFixture<BotRuns>
{
    private readonly BotRuns _runs;
    private readonly ITestOutputHelper _output;

    public BotPlayerSimTests(BotRuns runs, ITestOutputHelper output)
    {
        _runs = runs;
        _output = output;
    }

    [Fact]
    public void Report_AllBots_EverySessionFinishes()
    {
        foreach (BotRun run in _runs.All)
        {
            _output.WriteLine(run.Report());
            Assert.All(run.Sessions, s => Assert.True(s.Finished, run.Bot.Name));
        }
    }

    [Fact]
    public void Novice_WinsRoundOne()
    {
        double rate = _runs["Novice"].RoundWinRate(0);
        _output.WriteLine($"novice R1 win rate {rate:P2}");
        Assert.InRange(rate, 0.85, 1);
    }

    [Theory]
    [InlineData("Silent")]
    [InlineData("Retreater")]       // "fall back" every round, knowing nothing, must be no better than silence
    [InlineData("PushMidSpammer")]
    public void NoInformation_RarelyWinsARound(string bot)
    {
        double rate = _runs[bot].AnyRoundWinRate;
        _output.WriteLine($"{bot} round win rate {rate:P2}");
        Assert.InRange(rate, 0, 0.25);
    }

    [Theory]
    [InlineData("Novice", 700, 1200)]
    [InlineData("Average", 1500, 2200)]
    [InlineData("Gamer", 2600, 3400)]       // balance.md 3.2
    [InlineData("Expert", 3300, 3900)]
    public void MedianScore_IsInTheTargetBand(string bot, int min, int max)
    {
        double median = _runs[bot].Score(0.5);
        _output.WriteLine($"{bot} median {median}");
        Assert.InRange(median, min, max);
    }

    [Fact]
    public void ShoutingPushMid_EarnsNoTitle()
    {
        var cfg = new Balance();
        Assert.All(_runs["PushMidSpammer"].Sessions, s => Assert.InRange(s.Score, 0, cfg.TitleRookieMin - 1));
    }

    [Fact]
    public void SessionLength_P99_FitsTheBooth()
    {
        foreach (BotRun run in _runs.All)
        {
            _output.WriteLine($"{run.Bot.Name} length p99 {run.Length(0.99):F1} s");
            Assert.InRange(run.Length(0.99), 0, 140);
        }
    }

    [Fact]
    public void Rotation_IsPossibleInEveryRound()
    {
        var cfg = new Balance();
        double shortest = _runs.All.SelectMany(r => r.Sessions).Min(s => s.ShortestRotationTime);
        _output.WriteLine($"shortest time from last enemy reveal to fight {shortest:F2} s");
        Assert.True(shortest >= cfg.RotationSeconds, $"only {shortest:F2} s to rotate");
    }

    [Fact]
    public void Score_NeverExceedsTheTheoreticalMaximum()
    {
        Assert.All(_runs.All.SelectMany(r => r.Sessions), s => Assert.InRange(s.Score, 0, s.ScoreMax));
    }

    [Fact]
    public void Average_IsMostlyTitledShotcaller()
    {
        double share = _runs["Average"].TitleShare(Strings.Get(Strings.TitleShotcaller));
        _output.WriteLine($"average Shotcaller share {share:P2}");
        Assert.InRange(share, 0.40, 1);
    }
}

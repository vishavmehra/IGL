using IGL.Core.Config;
using IGL.Core.Leaderboard;

namespace IGL.Core.Tests.Leaderboard;

public class LeaderboardModelTests
{
    private static readonly DateOnly Today = new(2027, 2, 14);
    private readonly Balance _cfg = new();
    private readonly LeaderboardData _data = new();

    private int Add(string initials, int score, string mode = LeaderboardEntry.VoiceMode, DateOnly? day = null) =>
        LeaderboardModel.Add(_data, new LeaderboardEntry { Initials = initials, Score = score, Mode = mode },
            day ?? Today, _cfg);

    private static string[] Names(IEnumerable<LeaderboardEntry> entries) => entries.Select(e => e.Initials).ToArray();

    [Fact]
    public void Add_SeveralScores_RanksHighestFirst()
    {
        Assert.Equal(1, Add("AAA", 100));
        Assert.Equal(1, Add("BBB", 300));
        Assert.Equal(2, Add("CCC", 200));
        Assert.Equal(new[] { "BBB", "CCC", "AAA" }, Names(_data.Entries));
        Assert.Equal("2027-02-14", _data.Day);
    }

    [Fact]
    public void Add_TiedScore_KeepsEarlierFirst()
    {
        Add("AAA", 100);
        Assert.Equal(2, Add("BBB", 100));
        Assert.Equal(new[] { "AAA", "BBB" }, Names(_data.Entries));
        Assert.True(_data.Entries[0].Seq < _data.Entries[1].Seq);
    }

    [Fact]
    public void Add_BeyondDailyCap_ReturnsZeroAndDropsLowest()
    {
        var cfg = new Balance { DailySamplesCap = 2 };
        int AddCapped(int score) => LeaderboardModel.Add(
            _data, new LeaderboardEntry { Initials = "AAA", Score = score }, Today, cfg);
        AddCapped(30);
        AddCapped(20);
        Assert.Equal(0, AddCapped(10));
        Assert.Equal(1, AddCapped(40));
        Assert.Equal(new[] { 40, 30 }, _data.Entries.Select(e => e.Score));
    }

    [Fact]
    public void Add_KeyboardEntry_GoesToSeparateBoardAndSkipsAllTimeBest()
    {
        Add("VOI", 100);
        Assert.Equal(1, Add("KEY", 900, LeaderboardEntry.KeyboardMode));
        Assert.Equal(new[] { "VOI" }, Names(LeaderboardModel.Top(_data, false, _cfg)));
        Assert.Equal(new[] { "KEY" }, Names(LeaderboardModel.Top(_data, true, _cfg)));
        Assert.Equal(new AllTimeBest("VOI", 100, "2027-02-14"), _data.AllTimeBest);
    }

    [Fact]
    public void Top_MoreThanDisplayCount_ReturnsDisplayTopN()
    {
        for (var i = 0; i < _cfg.DisplayTopN + 3; i++) Add("AAA", i);
        Assert.Equal(_cfg.DisplayTopN, LeaderboardModel.Top(_data, false, _cfg).Count);
    }

    [Fact]
    public void Add_NextDay_ClearsBoardsAndKeepsAllTimeBest()
    {
        Add("OLD", 500);
        Add("KEY", 50, LeaderboardEntry.KeyboardMode);
        Add("NEW", 100, day: Today.AddDays(1));
        Assert.Equal(new[] { "NEW" }, Names(_data.Entries));
        Assert.Empty(_data.KeyboardEntries);
        Assert.Equal("2027-02-15", _data.Day);
        Assert.Equal("OLD", _data.AllTimeBest!.Initials);
    }

    [Fact]
    public void Rollover_SameDay_KeepsEntries()
    {
        Add("AAA", 100);
        LeaderboardModel.Rollover(_data, Today, _cfg);
        Assert.Single(_data.Entries);
    }

    [Fact]
    public void RecordPlay_ManyDays_KeepsOnlyHistoryDays()
    {
        for (var i = 0; i < _cfg.HistoryDays + 3; i++)
            LeaderboardModel.RecordPlay(_data, 500, Today.AddDays(i), _cfg);
        Assert.Equal(_cfg.HistoryDays, _data.DailyHistory.Count);
        Assert.Equal("2027-02-17", _data.DailyHistory[0].Day);
    }

    [Fact]
    public void RecordPlay_NoReactionOrOverCap_CountsPlaysAndCapsSamples()
    {
        var cfg = new Balance { DailySamplesCap = 2 };
        foreach (var ms in new int?[] { 100, null, 200, 300 }) LeaderboardModel.RecordPlay(_data, ms, Today, cfg);
        var day = Assert.Single(_data.DailyHistory);
        Assert.Equal(4, day.Plays);
        Assert.Equal(new[] { 200, 300 }, day.ReactionsMs);
    }

    [Fact]
    public void Percentile_NoSamplesToday_ReturnsNull()
    {
        LeaderboardModel.RecordPlay(_data, 500, Today.AddDays(-1), _cfg);
        Assert.Null(LeaderboardModel.Percentile(_data, 400, Today));
    }

    [Theory]
    [InlineData(100, 100)]
    [InlineData(500, 33)]   // equal is not slower
    [InlineData(600, 33)]
    [InlineData(900, 0)]
    public void Percentile_Samples_ReturnsShareSlower(int fastest, int expected)
    {
        foreach (var ms in new[] { 400, 500, 800 }) LeaderboardModel.RecordPlay(_data, ms, Today, _cfg);
        Assert.Equal(expected, LeaderboardModel.Percentile(_data, fastest, Today));
    }

    [Fact]
    public void NextDefaultTag_PriorDefaults_CountsBothBoards()
    {
        Assert.Equal("C9F1", LeaderboardModel.NextDefaultTag(_data, _cfg));
        Add("C9F1", 10);
        Add("C9F2", 10, LeaderboardEntry.KeyboardMode);
        Add("C9F", 10);   // typed initials, not a default tag
        Assert.Equal("C9F3", LeaderboardModel.NextDefaultTag(_data, _cfg));
    }

    [Fact]
    public void RemoveLast_TwoBoards_RemovesNewestOnly()
    {
        Add("AAA", 100);
        Add("BBB", 200, LeaderboardEntry.KeyboardMode);
        Add("CCC", 50);
        Assert.True(LeaderboardModel.RemoveLast(_data));
        Assert.Equal(new[] { "AAA" }, Names(_data.Entries));
        Assert.True(LeaderboardModel.RemoveLast(_data));
        Assert.Empty(_data.KeyboardEntries);
        Assert.Equal("AAA", _data.AllTimeBest!.Initials);
    }

    [Fact]
    public void RemoveLast_AllTimeBestEntry_FallsBackToNextThenNone()
    {
        Add("AAA", 100);
        Add("BAD", 900);
        LeaderboardModel.RemoveLast(_data);
        Assert.Equal("AAA", _data.AllTimeBest!.Initials);
        LeaderboardModel.RemoveLast(_data);
        Assert.Null(_data.AllTimeBest);
        Assert.False(LeaderboardModel.RemoveLast(_data));
    }

    [Fact]
    public void ClearToday_BothBoards_KeepsAllTimeBestAndHistory()
    {
        Add("AAA", 100);
        Add("BBB", 200, LeaderboardEntry.KeyboardMode);
        LeaderboardModel.RecordPlay(_data, 500, Today, _cfg);
        LeaderboardModel.ClearToday(_data);
        Assert.Empty(_data.Entries);
        Assert.Empty(_data.KeyboardEntries);
        Assert.NotNull(_data.AllTimeBest);
        Assert.Single(_data.DailyHistory);
    }
}

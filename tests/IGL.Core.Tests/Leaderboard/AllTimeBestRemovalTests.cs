using IGL.Core.Config;
using IGL.Core.Leaderboard;

namespace IGL.Core.Tests.Leaderboard;

public class AllTimeBestRemovalTests
{
    private static readonly DateOnly Day1 = new(2027, 2, 14);
    private static readonly DateOnly Day2 = Day1.AddDays(1);
    private static readonly AllTimeBest Top = new("TOP", 3000, "2027-02-14");

    private readonly Balance _cfg = new();
    private LeaderboardData _data = new();

    private void Add(string initials, int score, DateOnly day, string mode = LeaderboardEntry.VoiceMode) =>
        LeaderboardModel.Add(_data, new LeaderboardEntry { Initials = initials, Score = score, Mode = mode },
            day, _cfg);

    private void Remove() => Assert.True(LeaderboardModel.RemoveLast(_data));

    private void Restart() => _data = LeaderboardJson.Parse(LeaderboardJson.Serialize(_data)).Data;

    [Fact]
    public void RemoveLast_BestBeatenToday_RestoresEarlierDayBest()
    {
        Add("TOP", 3000, Day1);
        Add("BAD", 4000, Day2);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_TodayHasLowerEntry_EarlierDayBestWins()
    {
        Add("TOP", 3000, Day1);
        Add("LOW", 100, Day2);
        Add("BAD", 4000, Day2);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_AfterSaveAndLoad_RestoresEarlierDayBest()
    {
        Add("TOP", 3000, Day1);
        Restart();
        Add("BAD", 4000, Day2);
        Restart();
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_AfterClearToday_RestoresBestThatStood()
    {
        Add("TOP", 3000, Day1);
        Add("GUD", 3500, Day2);
        LeaderboardModel.ClearToday(_data);
        Restart();
        Add("BAD", 4000, Day2);
        Remove();
        Assert.Equal(new AllTimeBest("GUD", 3500, "2027-02-15"), _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_EarlierDayBestAndClearToday_RestoresEarlierDayBest()
    {
        Add("TOP", 3000, Day1);
        LeaderboardModel.ClearToday(_data);
        Add("BAD", 4000, Day2);
        LeaderboardModel.ClearToday(_data);
        Add("LOW", 100, Day2);
        Remove();
        Assert.Equal("BAD", _data.AllTimeBest!.Initials);   // ClearToday keeps it, so it stood
    }

    [Theory]
    [InlineData("2027-02-14")]
    [InlineData("2027-02-15")]   // the file was already saved today with an older best
    public void RemoveLast_FileWithoutNewField_KeepsEarlierDayBest(string fileDay)
    {
        _data = LeaderboardJson.Parse($$"""
            { "schema": 1, "day": "{{fileDay}}", "entries": [], "keyboardEntries": [],
              "allTimeBest": { "initials": "TOP", "score": 3000, "day": "2027-02-14" }, "dailyHistory": [] }
            """).Data;
        Assert.Equal(Top, _data.AllTimeBest);
        Add("BAD", 4000, Day2);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_FileWithoutNewFieldAndBestSetToday_FallsBackToTodaysNext()
    {
        _data = LeaderboardJson.Parse("""
            { "schema": 1, "day": "2027-02-15",
              "entries": [ { "initials": "BAD", "score": 4000, "seq": 2 },
                           { "initials": "LOW", "score": 100, "seq": 1 } ],
              "allTimeBest": { "initials": "BAD", "score": 4000, "day": "2027-02-15" } }
            """).Data;
        Remove();
        Assert.Equal(new AllTimeBest("LOW", 100, "2027-02-15"), _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_KeyboardEntries_NeverBecomeBest()
    {
        Add("TOP", 3000, Day1);
        Add("KEY", 9000, Day2, LeaderboardEntry.KeyboardMode);
        Add("BAD", 4000, Day2);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_EqualToEarlierDayBest_EarlierHolderStays()
    {
        Add("TOP", 3000, Day1);
        Add("TIE", 3000, Day2);
        Add("BAD", 4000, Day2);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
        Remove();
        Assert.Equal(Top, _data.AllTimeBest);
    }

    [Fact]
    public void RemoveLast_EqualScoresToday_FirstHolderStays()
    {
        Add("ONE", 500, Day1);
        Add("TWO", 500, Day1);
        Add("BAD", 900, Day1);
        Remove();
        Assert.Equal("ONE", _data.AllTimeBest!.Initials);
        Remove();
        Assert.Equal("ONE", _data.AllTimeBest!.Initials);
    }

    [Fact]
    public void Parse_HostilePreviousBest_IsDropped()
    {
        var data = LeaderboardJson.Parse(
            """{ "schema": 1, "previousBest": { "initials": "<b>", "score": 1, "day": "2027-02-14" } }""").Data;
        Assert.Null(data.PreviousBest);
    }
}

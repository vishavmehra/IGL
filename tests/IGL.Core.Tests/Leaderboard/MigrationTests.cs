using IGL.Core.Config;
using IGL.Core.Leaderboard;

namespace IGL.Core.Tests.Leaderboard;

public class MigrationTests
{
    private const string V0 = """
        { "day": "2027-02-14",
          "entries": [ { "initials": "RKM", "score": 2840, "title": "Pro Comms",
                         "fastestMs": 512, "mode": "voice", "at": "2027-02-14" } ],
          "allTimeBest": { "initials": "JXT", "score": 3120, "day": "2027-02-13" } }
        """;

    [Fact]
    public void Parse_NoSchemaField_MigratesToV1()
    {
        var result = LeaderboardJson.Parse(V0);
        Assert.Equal(LeaderboardReadStatus.Migrated, result.Status);
        Assert.Equal(0, result.FoundSchema);
        Assert.Equal(LeaderboardData.CurrentSchema, result.Data.Schema);
        Assert.Equal(2840, Assert.Single(result.Data.Entries).Score);
        Assert.Equal("JXT", result.Data.AllTimeBest!.Initials);
        Assert.Empty(result.Data.KeyboardEntries);
        Assert.Empty(result.Data.DailyHistory);
    }

    [Fact]
    public void Parse_FutureSchema_ReturnsFreshData()
    {
        var result = LeaderboardJson.Parse("""{ "schema": 7, "entries": "new shape" }""");
        Assert.Equal(LeaderboardReadStatus.NewerSchema, result.Status);
        Assert.Equal(7, result.FoundSchema);
        Assert.Empty(result.Data.Entries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{ "schema": "1" }""")]
    [InlineData("""{ "schema": -1 }""")]
    [InlineData("""{ "schema": 99999999999 }""")]
    [InlineData("""{ "schema": 1, "entries": 5 }""")]
    [InlineData("""{ "schema": 1, "entries": [ { "score": 1e40 } ] }""")]
    [InlineData("""{ "schema": 1, "day": "\ud800" }""")]
    public void Parse_Corrupt_ReturnsFreshDataWithoutThrowing(string json)
    {
        var result = LeaderboardJson.Parse(json);
        Assert.Equal(LeaderboardReadStatus.Corrupt, result.Status);
        Assert.Empty(result.Data.Entries);
    }

    [Fact]
    public void Parse_HugeFile_IsCorrupt()
    {
        var json = "{\"schema\":1,\"day\":\"" + new string('x', 2_000_000) + "\"}";
        Assert.Equal(LeaderboardReadStatus.Corrupt, LeaderboardJson.Parse(json).Status);
    }

    [Fact]
    public void Parse_NullLists_RepairsToEmpty()
    {
        var result = LeaderboardJson.Parse(
            """{ "schema": 1, "day": null, "entries": null, "keyboardEntries": null, "dailyHistory": null }""");
        Assert.Equal(LeaderboardReadStatus.Ok, result.Status);
        Assert.Equal("", result.Data.Day);
        Assert.Empty(result.Data.Entries);
        Assert.Empty(result.Data.KeyboardEntries);
        Assert.Empty(result.Data.DailyHistory);
    }

    [Fact]
    public void Parse_HostileValues_RepairsOrDrops()
    {
        var data = LeaderboardJson.Parse("""
            { "schema": 1, "day": "2027-02-14",
              "entries": [ null, { "initials": null }, { "initials": "<b>" },
                           { "initials": "LOW", "score": 1, "seq": -5 },
                           { "initials": "TOP", "score": 9, "fastestMs": -3, "title": null, "mode": "x" } ],
              "allTimeBest": { "initials": null, "score": 1, "day": "2027-02-14" },
              "dailyHistory": [ null, { "day": "bad" },
                                { "day": "2027-02-14", "plays": -4, "reactionsMs": [-1, 300] },
                                { "day": "2027-02-13", "reactionsMs": null } ] }
            """).Data;

        Assert.Equal(new[] { "TOP", "LOW" }, data.Entries.Select(e => e.Initials));
        Assert.Null(data.Entries[0].FastestMs);
        Assert.Equal("", data.Entries[0].Title);
        Assert.Equal(LeaderboardEntry.VoiceMode, data.Entries[0].Mode);
        Assert.Equal(0, data.Entries[1].Seq);
        Assert.Null(data.AllTimeBest);
        Assert.Equal(2, data.DailyHistory.Count);
        Assert.Equal(0, data.DailyHistory[0].Plays);
        Assert.Equal(new[] { 300 }, data.DailyHistory[0].ReactionsMs);
        Assert.Empty(data.DailyHistory[1].ReactionsMs);
    }

    [Fact]
    public void Serialize_ThenParse_RoundTrips()
    {
        var cfg = new Balance();
        var today = new DateOnly(2027, 2, 14);
        var data = new LeaderboardData();
        LeaderboardModel.Add(data,
            new LeaderboardEntry { Initials = "RKM", Score = -50, Title = "Rookie", At = "2027-02-14" }, today, cfg);
        LeaderboardModel.Add(data,
            new LeaderboardEntry { Initials = "C9F1", Score = 10, Mode = LeaderboardEntry.KeyboardMode }, today, cfg);
        LeaderboardModel.RecordPlay(data, 512, today, cfg);

        var json = LeaderboardJson.Serialize(data);
        var result = LeaderboardJson.Parse(json);

        Assert.Equal(LeaderboardReadStatus.Ok, result.Status);
        Assert.Equal(data.Entries, result.Data.Entries);
        Assert.Equal(data.KeyboardEntries, result.Data.KeyboardEntries);
        Assert.Equal(json, LeaderboardJson.Serialize(result.Data));
        foreach (var name in new[] { "schema", "day", "entries", "keyboardEntries", "allTimeBest", "dailyHistory",
                     "initials", "score", "title", "fastestMs", "mode", "at", "plays", "reactionsMs" })
            Assert.Contains($"\"{name}\":", json);
    }

    [Fact]
    public void Serialize_FullCaps_StaysUnderSizeBudget()
    {
        var cfg = new Balance();
        var first = new DateOnly(2027, 2, 8);
        var data = new LeaderboardData();
        for (var day = 0; day < cfg.HistoryDays; day++)
            for (var i = 0; i < cfg.DailySamplesCap; i++)
                LeaderboardModel.RecordPlay(data, 99_999, first.AddDays(day), cfg);
        var last = first.AddDays(cfg.HistoryDays - 1);
        foreach (var mode in new[] { LeaderboardEntry.VoiceMode, LeaderboardEntry.KeyboardMode })
            for (var i = 0; i < cfg.DailySamplesCap; i++)
                LeaderboardModel.Add(data, new LeaderboardEntry
                {
                    Initials = "C9F999", Score = 9999, Title = "Captain Material",
                    FastestMs = 99_999, Mode = mode, At = "2027-02-14",
                }, last, cfg);

        var json = LeaderboardJson.Serialize(data);

        Assert.True(json.Length < 200 * 1024, $"size was {json.Length}");
        Assert.Equal(LeaderboardReadStatus.Ok, LeaderboardJson.Parse(json).Status);
    }
}

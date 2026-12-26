using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;
using IGL.Game.Board;

/// <summary>AT-09: the board file across a restart. A restart is a new store on the same path.</summary>
public sealed class LeaderboardStoreTests : IDisposable
{
    private static readonly Balance Cfg = new();

    private readonly string _folder = Directory.CreateTempSubdirectory("igl-board-").FullName;
    private readonly Day _day = new();

    private sealed class Day : IDayProvider
    {
        public DateOnly Today { get; set; } = new(2027, 2, 14);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string File_ => Path.Combine(_folder, "leaderboard.json");

    private JsonLeaderboardStore Restart() => new(File_, _day, Cfg);

    private string SaveABoard()
    {
        var store = Restart();
        var data = store.Load();
        LeaderboardModel.Add(data, new LeaderboardEntry { Initials = "VOI", Score = 900 }, _day.Today, Cfg);
        LeaderboardModel.Add(data, new LeaderboardEntry { Initials = "KEY", Score = 1500, Mode = LeaderboardEntry.KeyboardMode }, _day.Today, Cfg);
        LeaderboardModel.RecordPlay(data, 640, _day.Today, Cfg);
        store.Save(data);
        Assert.Null(store.Problem);
        return LeaderboardJson.Serialize(data);
    }

    [Fact]
    public void Both_boards_and_the_best_survive_a_restart()
    {
        string saved = SaveABoard();

        var store = Restart();
        var loaded = store.Load();

        Assert.Equal(saved, LeaderboardJson.Serialize(loaded));
        Assert.Equal("VOI", Assert.Single(loaded.Entries).Initials);
        Assert.Equal("KEY", Assert.Single(loaded.KeyboardEntries).Initials);
        Assert.Equal("VOI", loaded.AllTimeBest!.Initials);   // keyboard scores never take it
        Assert.Equal(saved, LeaderboardJson.Serialize(store.Snapshot()));
    }

    [Fact]
    public void A_restart_the_next_day_clears_the_boards_and_keeps_the_best()
    {
        SaveABoard();
        _day.Today = _day.Today.AddDays(1);

        var store = Restart();
        var data = store.Load();
        var shown = store.Snapshot();
        Assert.Empty(shown.Entries);
        Assert.Empty(shown.KeyboardEntries);
        LeaderboardModel.Rollover(data, _day.Today, Cfg);
        store.Save(data);

        var again = Restart().Load();
        Assert.Equal("2027-02-15", again.Day);
        Assert.Empty(again.Entries);
        Assert.Empty(again.KeyboardEntries);
        Assert.Equal(900, again.AllTimeBest!.Score);
        Assert.Equal("2027-02-14", Assert.Single(again.DailyHistory).Day);
    }

    [Theory]
    [InlineData("half", "Corrupt")]
    [InlineData("garbage", "Corrupt")]
    [InlineData("empty", "Corrupt")]
    [InlineData("newer", "NewerSchema")]
    public void A_damaged_file_is_backed_up_and_the_board_starts_clean(string damage, string reason)
    {
        string saved = SaveABoard();
        string bad = damage switch
        {
            "half" => saved[..(saved.Length / 2)],
            "garbage" => "\0\0\0\0 not json",
            "empty" => "",
            _ => "{\"schema\":99}",
        };
        File.WriteAllText(File_, bad);

        var store = Restart();
        var loaded = store.Load();

        Assert.Empty(loaded.Entries);
        Assert.Empty(loaded.KeyboardEntries);
        Assert.Null(loaded.AllTimeBest);
        string backup = Assert.Single(Directory.GetFiles(_folder, $"leaderboard.json.{reason}-*.bak"));
        Assert.Equal(bad, File.ReadAllText(backup));
        store.Save(loaded);
        Assert.Equal(LeaderboardJson.Serialize(loaded), File.ReadAllText(File_));
    }

    /// <summary>A power cut during a save leaves a half-written temp file next to the old board.</summary>
    [Fact]
    public void A_half_written_temp_file_leaves_the_old_board_in_place()
    {
        string saved = SaveABoard();
        File.WriteAllText(File_ + ".tmp", saved[..(saved.Length / 2)]);

        var store = Restart();
        var loaded = store.Load();

        Assert.Equal(saved, LeaderboardJson.Serialize(loaded));
        store.Save(loaded);
        Assert.Equal(new[] { File_ }, Directory.GetFiles(_folder));
    }
}

using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Godot;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;

namespace IGL.Game.Board;

/// <summary>The leaderboard file. A power cut leaves the old file or the new one, never half of one.</summary>
public sealed class JsonLeaderboardStore : ILeaderboardStore
{
    private const int ReadTries = 5;
    private const int RetryMs = 100;   // long enough for a virus scan or sync client to let go

    private string _path;
    private readonly IDayProvider _day;
    private readonly Balance _cfg;
    private string _json = "";
    private LeaderboardData? _copy;
    private string? _loadError;
    private string? _saveError;

    public JsonLeaderboardStore(string path, IDayProvider day, Balance cfg)
    {
        _path = path;
        _day = day;
        _cfg = cfg;
    }

    /// <summary>Non-null while staff should know the board is not reaching its normal file.</summary>
    public string? Problem => _saveError ?? _loadError;

    public LeaderboardData Load()
    {
        var data = new LeaderboardData();
        try
        {
            if (File.Exists(_path))
            {
                var result = LeaderboardJson.Parse(ReadWithRetry());
                data = result.Data;
                if (result.Status is LeaderboardReadStatus.Corrupt or LeaderboardReadStatus.NewerSchema)
                {
                    BackUp(result.Status.ToString());
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Leaderboard unreadable: {e.Message}");
            BackUp("Unreadable");   // the next save would otherwise overwrite it
        }

        Remember(data);
        return data;
    }

    public void Save(LeaderboardData data)
    {
        Remember(data);
        var temp = _path + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, System.IO.FileAccess.Write))
            {
                stream.Write(Encoding.UTF8.GetBytes(_json));
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, _path, overwrite: true);
            _saveError = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The engine keeps the board in memory and saves again after the next session.
            _saveError = Strings.Format(Strings.StaffBoardNotSaved, ("error", e.Message));
            GD.PushWarning(_saveError);
        }
    }

    /// <summary>Today's view of the board as last loaded or saved, detached from the engine's copy.</summary>
    public LeaderboardData Snapshot()
    {
        _copy ??= LeaderboardJson.Parse(_json).Data;
        var today = _day.Today;
        if (_copy.Day != today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
        {
            LeaderboardModel.Rollover(_copy, today, _cfg);
        }

        return _copy;
    }

    private void Remember(LeaderboardData data)
    {
        _json = LeaderboardJson.Serialize(data);
        _copy = null;
    }

    // Startup only, so blocking the main thread here costs nothing a player can see.
    private string ReadWithRetry()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return File.ReadAllText(_path, Encoding.UTF8);
            }
            catch (Exception e) when ((e is IOException or UnauthorizedAccessException) && attempt < ReadTries)
            {
                Thread.Sleep(RetryMs);
            }
        }
    }

    // A file that cannot be moved aside is never written over: this run saves next to it instead.
    private void BackUp(string reason)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        try
        {
            File.Move(_path, $"{_path}.{reason}-{stamp}.bak", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _path = $"{_path}.side-{stamp}.json";
            _loadError = Strings.Format(Strings.StaffBoardFallback, ("file", Path.GetFileName(_path)));
            GD.PushWarning($"{_loadError} ({e.Message})");
        }
    }
}

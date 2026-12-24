using System;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;

namespace IGL.Game.Board;

/// <summary>The leaderboard file. A power cut leaves the old file or the new one, never half of one.</summary>
public sealed class JsonLeaderboardStore : ILeaderboardStore
{
    private readonly string _path;
    private readonly IDayProvider _day;
    private readonly Balance _cfg;
    private string _json = "";
    private LeaderboardData? _copy;

    public JsonLeaderboardStore(string path, IDayProvider day, Balance cfg)
    {
        _path = path;
        _day = day;
        _cfg = cfg;
    }

    public LeaderboardData Load()
    {
        var data = new LeaderboardData();
        try
        {
            if (File.Exists(_path))
            {
                var result = LeaderboardJson.Parse(File.ReadAllText(_path, Encoding.UTF8));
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
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The engine keeps the board in memory and saves again after the next session.
            GD.PushWarning($"Leaderboard not saved: {e.Message}");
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

    private void BackUp(string reason)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        try
        {
            File.Move(_path, $"{_path}.{reason}-{stamp}.bak", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Leaderboard backup failed: {e.Message}");
        }
    }
}

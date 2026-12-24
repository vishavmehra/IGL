#if DEBUG
using System.Globalization;
using Godot;

namespace IGL.Game.Dev;

/// <summary>
/// User arguments (after --) for the automatic player. Example:
/// -- --auto=cycle --minutes=10. Any of them moves the leaderboard to a separate file.
/// </summary>
public sealed record DevOptions(string Auto, double Minutes, int Sessions, string Shots, string Log,
                                string Board, bool Voice)
{
    public static DevOptions? Parse()
    {
        var auto = Value("auto");
        if (auto.Length == 0)
        {
            return null;
        }

        var board = Value("board");
        double.TryParse(Value("minutes"), NumberStyles.Float, CultureInfo.InvariantCulture, out var minutes);
        int.TryParse(Value("sessions"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sessions);
        board = System.IO.Path.GetFileName(board);   // never a path out of user://

        // The real board must be unreachable from here, whatever was typed.
        if (board.Length == 0 || board.Equals("leaderboard.json", System.StringComparison.OrdinalIgnoreCase))
        {
            board = "leaderboard_auto.json";
        }

        return new DevOptions(auto, minutes, sessions, Value("shots"), Value("log"), board,
                              Value("voice") == "1");
    }

    private static string Value(string name)
    {
        var prefix = "--" + name + "=";
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith(prefix, System.StringComparison.Ordinal))
            {
                return arg[prefix.Length..];
            }
        }

        return "";
    }
}
#endif

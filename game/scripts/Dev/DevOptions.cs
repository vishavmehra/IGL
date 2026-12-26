#if DEBUG
using System.Globalization;
using Godot;

namespace IGL.Game.Dev;

/// <summary>
/// User arguments (after --) for the automatic player. Example:
/// -- --auto=cycle --minutes=10, or -- --auto=stress --wav=folder. Any of them moves the leaderboard to a separate file.
/// --voice=1 fakes a working recogniser; --mic=1 runs the real one while the player injects the words.
/// --wav=folder runs the real voice path on recorded clips instead of the microphone, which stays shut.
/// </summary>
public sealed record DevOptions(string Auto, double Minutes, int Sessions, string Shots, string Log,
                                string Board, bool Voice, bool Mic, string Wav)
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

        // The player presses no keys for calls in voice mode, which the real source needs too.
        var wav = Value("wav");
        var mic = wav.Length == 0 && Value("mic") == "1";
        // Stress holds the talk button, so it needs a voice mode; performance.md 3.2 runs it for 5 minutes.
        var stress = auto == "stress";
        if (stress && minutes <= 0 && sessions <= 0)
        {
            minutes = 5;
        }

        return new DevOptions(auto, minutes, sessions, Value("shots"), Value("log"), board,
                              stress || mic || wav.Length > 0 || Value("voice") == "1", mic, wav);
    }

    /// <summary>--seed=&lt;n&gt; works with or without the automatic player.</summary>
    public static ulong? Seed() =>
        ulong.TryParse(Value("seed"), NumberStyles.None, CultureInfo.InvariantCulture, out var seed) ? seed : null;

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

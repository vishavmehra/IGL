using System;
using System.IO;
using System.Text;
using Godot;

namespace IGL.Game.Boot;

/// <summary>
/// Device choices from user://settings.cfg (env.template.md 10). A missing or broken file means
/// defaults: exported builds open fullscreen for the booth, runs from the editor stay windowed.
/// </summary>
public sealed record Settings(bool KeyboardMode, bool Fullscreen)
{
    private const string DefaultPath = "user://settings.cfg";

    /// <summary>Empty means the system default.</summary>
    public string MicDevice { get; init; } = "";

    /// <summary>Screen index of the leaderboard window; -1 means choose automatically.</summary>
    public int BoardScreen { get; init; } = -1;

    public bool ReducedMotion { get; init; }

    /// <summary>Screen index of the game window; -1 means where the system puts it.</summary>
    public int GameScreen { get; init; } = -1;

    /// <summary>Set by developer runs, which press staff keys and must not change the booth's choices.</summary>
    public static bool ReadOnly { get; set; }

    /// <summary>Staff override for very loud halls: how far above the room a voice must be.</summary>
    public double? VadMarginOverrideDb { get; init; }

    public static Settings Load(string path = DefaultPath)
    {
        bool booth = !OS.HasFeature("editor");   // VERIFY IN GODOT EXPORT: absent in exported builds
        ConfigFile? file = null;
        try
        {
            file = Read(path, out _);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Settings not read: {e.Message}");
        }

        if (file is null)
        {
            return new Settings(false, booth);
        }

        // Staff may follow the runbook's key name, so it counts until the game's own key exists.
        bool keyboard = Flag(file, "input", "keyboard_mode", Flag(file, "input", "keyboard_mode_default", false));
        var mic = file.GetValue("audio", "input_device", "");
        var screen = file.GetValue("display", "board_screen", -1);
        var game = file.GetValue("display", "game_screen", -1);
        return new Settings(keyboard, Flag(file, "display", "fullscreen", booth))
        {
            MicDevice = mic.VariantType == Variant.Type.String ? mic.AsString() : "",
            BoardScreen = screen.VariantType == Variant.Type.Int ? screen.AsInt32() : -1,
            ReducedMotion = Flag(file, "display", "reduced_motion", false),
            GameScreen = game.VariantType == Variant.Type.Int ? game.AsInt32() : -1,
            VadMarginOverrideDb = Margin(file.GetValue("voice", "vad_margin_override_db", "")),
        };
    }

    public static bool SaveMicDevice(string device) => Save("audio", "input_device", device);

    public static bool SaveBoardScreen(int screen) => Save("display", "board_screen", screen);

    public static bool SaveGameScreen(int screen) => Save("display", "game_screen", screen);

    public static bool SaveFullscreen(bool full) => Save("display", "fullscreen", full);

    public static bool SaveKeyboardMode(bool keyboard) => Save("input", "keyboard_mode", keyboard);

    /// <summary>
    /// Changes one value and keeps every other one, known or not. Comments are not kept: ConfigFile
    /// drops them. A file that cannot be parsed is first moved aside for staff to repair. Returns
    /// false, with the old file untouched, when the disk refuses.
    /// </summary>
    public static bool Save(string section, string key, Variant value, string path = DefaultPath)
    {
        if (ReadOnly && path == DefaultPath)
        {
            return false;
        }

        try
        {
            string target = ProjectSettings.GlobalizePath(path);
            var file = Read(path, out bool broken);
            if (broken)
            {
                string aside = $"{target}.broken-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}";
                File.Move(target, aside);
                GD.PushWarning($"Unreadable settings kept as {aside}.");
            }

            file ??= new ConfigFile();
            file.SetValue(section, key, value);

            // Flushed to the disk and then swapped in, so a power cut leaves the old or the new file.
            string temporary = target + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, System.IO.FileAccess.Write))
            {
                stream.Write(Encoding.UTF8.GetBytes(file.EncodeToText()));
                stream.Flush(true);
            }

            File.Move(temporary, target, true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Settings not saved: {e.Message}");
            return false;
        }
    }

    // A file that exists but cannot be opened throws: it must not be mistaken for a broken one and
    // replaced by a file holding a single value.
    private static ConfigFile? Read(string path, out bool broken)
    {
        broken = false;
        string text;
        try
        {
            text = File.ReadAllText(ProjectSettings.GlobalizePath(path));   // also strips Notepad's BOM
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }

        var file = new ConfigFile();
        if (file.Parse(text) == Error.Ok)
        {
            return file;
        }

        broken = true;
        GD.PushWarning($"{path} is broken; using defaults.");
        return null;
    }

    // Anything outside a plausible gap would leave the booth deaf or always "speaking": ignore it.
    private static double? Margin(Variant value) =>
        value.VariantType is Variant.Type.Int or Variant.Type.Float && value.AsDouble() is >= 3 and <= 40
            ? value.AsDouble()
            : null;

    private static bool Flag(ConfigFile file, string section, string key, bool fallback)
    {
        var value = file.GetValue(section, key, fallback);
        return value.VariantType is Variant.Type.Bool or Variant.Type.Int ? value.AsBool() : fallback;
    }
}

using Godot;

namespace IGL.Game.Boot;

/// <summary>
/// Device choices from user://settings.cfg. A missing or broken file means defaults: exported builds
/// open fullscreen for the booth, runs from the editor stay windowed.
/// </summary>
public sealed record Settings(bool KeyboardMode, bool Fullscreen)
{
    private const string Path = "user://settings.cfg";

    public static Settings Load()
    {
        bool booth = !OS.HasFeature("editor");   // VERIFY IN GODOT EXPORT: absent in exported builds
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok)
        {
            return new Settings(false, booth);
        }

        return new Settings(
            file.GetValue("input", "keyboard_mode", false).AsBool(),
            file.GetValue("display", "fullscreen", booth).AsBool());
    }
}

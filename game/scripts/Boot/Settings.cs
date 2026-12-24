using Godot;

namespace IGL.Game.Boot;

/// <summary>Device choices from user://settings.cfg. A missing or broken file means defaults.</summary>
public sealed record Settings(bool KeyboardMode, bool Fullscreen)
{
    private const string Path = "user://settings.cfg";

    public static Settings Load()
    {
        var file = new ConfigFile();
        if (file.Load(Path) != Error.Ok)
        {
            return new Settings(false, false);
        }

        return new Settings(
            file.GetValue("input", "keyboard_mode", false).AsBool(),
            file.GetValue("display", "fullscreen", false).AsBool());
    }
}

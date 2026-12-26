// The one engine call the game files compiled into this project make; the tests run without Godot.
namespace Godot;

internal static class GD
{
    public static void PushWarning(string what) { }
}

using System.Text.RegularExpressions;

namespace IGL.Voice.Tests;

public class ProjectImportTests
{
    [Fact]
    public void Assets_are_imported_one_at_a_time()
    {
        // Parallel import crashes Godot 4.7.2 now and then, which breaks a fresh checkout or an export.
        Assert.Contains("import/use_multiple_threads=false", File.ReadAllText(Path.Combine(Game(), "project.godot")));
    }

    [Fact]
    public void Input_actions_are_not_named_by_a_literal_at_the_call()
    {
        // Each literal makes a native StringName that only the .NET finalizer releases.
        var bad = Directory.EnumerateFiles(Path.Combine(Game(), "scripts"), "*.cs", SearchOption.AllDirectories)
            .Where(file => Regex.IsMatch(File.ReadAllText(file), "IsAction\\w*\\(\""));
        Assert.Empty(bad);
    }

    private static string Game()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "game", "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "game");
    }
}

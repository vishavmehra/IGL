namespace IGL.Voice.Tests;

public class ProjectImportTests
{
    [Fact]
    public void Assets_are_imported_one_at_a_time()
    {
        // Parallel import crashes Godot 4.7.2 now and then, which breaks a fresh checkout or an export.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "game", "project.godot"))) dir = dir.Parent;
        Assert.NotNull(dir);
        Assert.Contains("import/use_multiple_threads=false",
            File.ReadAllText(Path.Combine(dir.FullName, "game", "project.godot")));
    }
}

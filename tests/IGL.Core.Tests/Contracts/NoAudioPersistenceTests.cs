using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;

namespace IGL.Core.Tests.Contracts;

/// <summary>
/// Protected contract (testing.md 2): no voice data reaches disk. Core is checked in its built assembly.
/// There is no Shell test assembly, so the Shell's audio code is checked as source text.
/// </summary>
public sealed class NoAudioPersistenceTests
{
    private const string AnyFileApi = @"\bFileAccess\b|\bFile(Stream|Info)?\s*[.(]|\b(Stream|Binary)Writer\b|SaveToWav";
    private const string FileWrite =
        @"\bFile\.(Write|Append|Create|Open|Copy|Move|Replace)|\bFileStream\b|\b(Stream|Binary)Writer\b|FileAccess\.Open|SaveToWav";

    [Fact]
    public void Core_references_no_file_type()
    {
        using var stream = File.OpenRead(typeof(Balance).Assembly.Location);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();

        var types = metadata.TypeReferences.Select(metadata.GetTypeReference)
            .Select(t => metadata.GetString(t.Namespace) + "." + metadata.GetString(t.Name))
            .ToList();

        Assert.Contains("System.Object", types);
        Assert.DoesNotContain(types, t => Regex.IsMatch(t,
            @"^System\.IO\.(File|Directory|FileSystem|StreamWriter|BinaryWriter|IsolatedStorage)"));
    }

    /// <summary>Nothing that crosses the Core boundary or is saved can carry sound.</summary>
    [Fact]
    public void No_input_event_state_or_saved_type_can_hold_audio()
    {
        var roots = typeof(SessionState).Assembly.GetTypes()
            .Where(t => t.IsSubclassOf(typeof(InputEvent)) || t.IsSubclassOf(typeof(GameEvent)))
            .Append(typeof(SessionState))
            .Append(typeof(LeaderboardData));
        var seen = new HashSet<Type>();
        var queue = new Queue<Type>(roots);
        var audio = new List<string>();
        Type[] sample = { typeof(byte), typeof(sbyte), typeof(short), typeof(ushort), typeof(float) };

        while (queue.TryDequeue(out Type? type))
        {
            if (!seen.Add(type))
            {
                continue;
            }

            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                Type held = field.FieldType;
                Type[] parts = held.IsArray ? new[] { held.GetElementType()! } : held.GetGenericArguments();
                if (parts.Any(sample.Contains) || typeof(Stream).IsAssignableFrom(held))
                {
                    audio.Add($"{type.Name}.{field.Name}");
                }

                foreach (Type next in parts.Append(held).Where(p => p.Assembly == typeof(Balance).Assembly))
                {
                    queue.Enqueue(next);
                }
            }
        }

        Assert.Contains(typeof(LeaderboardEntry), seen);
        Assert.Empty(audio);
    }

    /// <summary>
    /// Code that handles the microphone may touch no file API at all; playback code may read bundled files
    /// but not write. Passes with nothing to check until the Shell has audio scripts.
    /// </summary>
    [Fact]
    public void Shell_audio_code_writes_no_file()
    {
        string root = RepositoryRoot();
        string game = Path.Combine(root, "game");
        if (!Directory.Exists(game))
        {
            return;
        }

        var broken = new List<string>();
        foreach (string file in Directory.EnumerateFiles(game, "*.cs", SearchOption.AllDirectories))
        {
            string path = Path.GetRelativePath(root, file).Replace('\\', '/');
            string name = Path.GetFileName(file);
            bool microphone = path.Contains("/Speech/") || Regex.IsMatch(name, "Replay|Mic|Vad|Capture|AudioPipe");
            if (path.Contains("/.godot/") || !(microphone || path.Contains("/Audio/")))
            {
                continue;
            }

            if (Regex.IsMatch(File.ReadAllText(file), microphone ? AnyFileApi : FileWrite))
            {
                broken.Add(path);
            }
        }

        Assert.Empty(broken);
    }

    /// <summary>The replay code handles the player's voice, so it may touch no file API at all.</summary>
    [Fact]
    public void Shell_playback_code_touches_no_file()
    {
        Assert.Empty(ShellFiles("Playback", AnyFileApi));
    }

    /// <summary>Boot writes settings and the session log, so it may hold nothing that samples could be in.</summary>
    [Fact]
    public void Shell_boot_code_handles_no_audio_data()
    {
        Assert.Empty(ShellFiles("Boot",
            @"SaveToWav|AudioStreamWav|AudioEffect(Record|Capture)|ReplayAudioBuffer|ReplayClip|ClipFor|\b(short|byte|float)\[\]"));
    }

    // Empty when there is no Shell; a Shell without the folder fails, so a rename cannot hide the code.
    private static List<string> ShellFiles(string folder, string forbidden)
    {
        string scripts = Path.Combine(RepositoryRoot(), "game", "scripts");
        if (!Directory.Exists(scripts))
        {
            return new List<string>();
        }

        string[] files = Directory.GetFiles(Path.Combine(scripts, folder), "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        return files.Where(file => Regex.IsMatch(File.ReadAllText(file), forbidden))
            .Select(file => Path.GetFileName(file)!)
            .ToList();
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src", "IGL.Core")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("repository root not found above the test assembly");
    }
}

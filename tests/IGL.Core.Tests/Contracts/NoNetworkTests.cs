using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text.RegularExpressions;
using IGL.Core.Config;

namespace IGL.Core.Tests.Contracts;

/// <summary>
/// The analyzer version that runs on .NET 8 cannot ban a namespace, only listed types.
/// This closes the gap: no type reference in the built assembly may come from System.Net.
/// There is no Shell test assembly, so everything under game/ is checked as source and scene text.
/// </summary>
public class NoNetworkTests
{
    // Nothing is allowed: the booth is offline, so there is no list of exceptions to grow.
    private static readonly Regex NetworkApi = new(string.Join("|",
        // .NET
        @"\bSystem\.Net\b",
        @"\b(WebClient|WebRequest|HttpWebRequest|TcpClient|TcpListener|UdpClient|Socket|Dns)\b",
        @"\b(DllImport|LibraryImport)\s*\(\s*""(ws2_32|wininet|winhttp)",
        // Godot: C# names and the class names written in scene files
        @"\b(HttpClient|HTTPClient|HttpRequest|HTTPRequest)\b",
        @"\bWeb(Socket|Rtc|RTC)\w*",
        @"\b(TcpServer|TCPServer|UdpServer|UDPServer|DtlsServer|DTLSServer)\b",
        @"\b(StreamPeer(Tcp|TCP|Tls|TLS)|PacketPeer(Udp|UDP|Dtls|DTLS))\b",
        @"\bENet\w*",
        @"\bMultiplayer(Api|API|Peer|Synchronizer|Spawner)?\b",
        @"\[Rpc\b|\bRpc(Id)?\s*\(",
        @"\b(Upnp|UPNP)\w*",
        @"\bIP\.(ResolveHostname|GetLocal)\w*",
        // Ways to hand the job to another program or a browser
        @"\bOS\.(ShellOpen|ShellShowInFileManager|Execute|ExecuteWithPipe|CreateProcess|CreateInstance)\b",
        @"\bProcess\.Start\b|\bProcessStartInfo\b",
        @"\bLinkButton\b"), RegexOptions.Compiled);

    [Fact]
    public void Core_references_no_System_Net_type()
    {
        using var stream = File.OpenRead(typeof(Balance).Assembly.Location);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();

        var namespaces = metadata.TypeReferences
            .Select(handle => metadata.GetString(metadata.GetTypeReference(handle).Namespace))
            .ToList();

        Assert.Contains("System", namespaces);
        Assert.DoesNotContain(namespaces, ns => ns == "System.Net" || ns.StartsWith("System.Net.", StringComparison.Ordinal));
    }

    [Fact]
    public void Shell_uses_no_network_api()
    {
        string root = RepositoryRoot();
        string[] kinds = { ".cs", ".csproj", ".gd", ".tscn", ".tres", ".godot" };
        var files = Directory.EnumerateFiles(Path.Combine(root, "game"), "*", SearchOption.AllDirectories)
            .Where(file => kinds.Contains(Path.GetExtension(file)))
            .Select(file => (Full: file, Path: Path.GetRelativePath(root, file).Replace('\\', '/')))
            .Where(file => !Regex.IsMatch(file.Path, @"/(\.godot|bin|obj)/"))
            .ToList();

        var broken = files.SelectMany(file => File.ReadLines(file.Full)
                .Select((text, index) => (Match: NetworkApi.Match(text), Line: index + 1))
                .Where(line => line.Match.Success)
                .Select(line => $"{file.Path}:{line.Line} {line.Match.Value}"))
            .ToList();

        // A moved folder must not turn this into a test of nothing.
        Assert.Contains(files, file => file.Path == "game/scripts/Boot/App.cs");
        Assert.True(broken.Count == 0, "network API in the Shell:\n" + string.Join("\n", broken));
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

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using IGL.Core.Config;

namespace IGL.Core.Tests.Contracts;

/// <summary>
/// The analyzer version that runs on .NET 8 cannot ban a namespace, only listed types.
/// This closes the gap: no type reference in the built assembly may come from System.Net.
/// </summary>
public class NoNetworkTests
{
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
}

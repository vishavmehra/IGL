using IGL.Core.Infra;

namespace IGL.Core.Tests.Helpers;

public sealed class FakeClock : IClock
{
    public double Now { get; private set; }

    public void Advance(double seconds) => Now += seconds;
}

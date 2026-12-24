using IGL.Core.Infra;

namespace IGL.Core.Tests.Helpers;

public sealed class FixedDayProvider : IDayProvider
{
    public DateOnly Today { get; set; } = new(2027, 2, 14);
}

using IGL.Core.Infra;

namespace IGL.Core.Tests.Helpers;

/// <summary>Returns the scripted values in order, then repeats the last one.</summary>
public sealed class FixedRng : IRng
{
    private readonly double[] _values;
    private int _index;

    public FixedRng(params double[] values) => _values = values.Length > 0 ? values : new[] { 0.0 };

    public double NextDouble() => _values[Math.Min(_index++, _values.Length - 1)];

    public int Next(int max) => Math.Min((int)(NextDouble() * max), max - 1);

    public IRng Fork(ulong salt) => this;
}

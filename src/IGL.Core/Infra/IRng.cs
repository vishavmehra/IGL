namespace IGL.Core.Infra;

public interface IRng
{
    /// <summary>[0, 1).</summary>
    double NextDouble();

    /// <summary>[0, max). max must be positive.</summary>
    int Next(int max);

    /// <summary>Independent child stream. Depends only on this generator's seed and the salt, not on how much was drawn.</summary>
    IRng Fork(ulong salt);
}

using System;

namespace IGL.Core.Infra;

/// <summary>PCG32 (pcg-random.org). Golden tests depend on this exact sequence: do not change it.</summary>
public sealed class SeededRng : IRng
{
    public const ulong DefaultStream = 54;
    private const ulong Multiplier = 6364136223846793005UL;
    private const ulong Gamma = 0x9E3779B97F4A7C15UL;

    private readonly ulong _seed;
    private readonly ulong _stream;
    private readonly ulong _increment;
    private ulong _state;

    public SeededRng(ulong seed, ulong stream = DefaultStream)
    {
        _seed = seed;
        _stream = stream;
        _increment = (stream << 1) | 1UL;
        NextUInt32();
        _state += seed;
        NextUInt32();
    }

    public uint NextUInt32()
    {
        ulong old = _state;
        _state = unchecked(old * Multiplier + _increment);
        uint shifted = (uint)(((old >> 18) ^ old) >> 27);
        int rotation = (int)(old >> 59);
        return (shifted >> rotation) | (shifted << (-rotation & 31));
    }

    public double NextDouble()
    {
        ulong high = NextUInt32();
        ulong bits = (high << 32) | NextUInt32();
        return (bits >> 11) * (1.0 / (1UL << 53));
    }

    public int Next(int max)
    {
        if (max <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(max));
        }

        uint bound = (uint)max;
        // Rejection sampling: plain modulo would favour low values.
        uint threshold = unchecked(0u - bound) % bound;
        uint value;
        do
        {
            value = NextUInt32();
        }
        while (value < threshold);

        return (int)(value % bound);
    }

    public IRng Fork(ulong salt) => new SeededRng(Mix(_seed ^ Mix(salt)), Mix(unchecked(_stream + salt)));

    /// <summary>SplitMix64 step: decorrelates related seeds (next session, forked streams).</summary>
    public static ulong Mix(ulong value)
    {
        unchecked
        {
            ulong z = value + Gamma;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}

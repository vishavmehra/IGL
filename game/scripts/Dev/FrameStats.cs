#if DEBUG
using System;

namespace IGL.Game.Dev;

/// <summary>
/// Times in milliseconds, kept as a histogram so that adding one allocates nothing and an hour of
/// frames costs the same memory as a second. Percentiles are good to one step.
/// </summary>
public sealed class FrameStats
{
    private const double StepMs = 0.05;
    private const int Steps = 10_000;   // up to 500 ms; anything longer shares the last step

    private readonly int[] _bins = new int[Steps];
    private double _sum;

    public int Count { get; private set; }

    public double Worst { get; private set; }

    public double Average => Count == 0 ? 0 : _sum / Count;

    public void Add(double ms)
    {
        _bins[Math.Clamp((int)(ms / StepMs), 0, Steps - 1)]++;
        _sum += ms;
        Count++;
        Worst = Math.Max(Worst, ms);
    }

    /// <summary>Nearest rank, p between 0 and 1; 0 when nothing was added.</summary>
    public double Percentile(double p)
    {
        int rank = Math.Max(1, (int)Math.Ceiling(p * Count));
        for (int i = 0, seen = 0; i < Steps; i++)
        {
            seen += _bins[i];
            if (seen >= rank)
            {
                return Math.Min((i + 1) * StepMs, Worst);
            }
        }

        return Worst;
    }

    public void Clear()
    {
        Array.Clear(_bins);
        _sum = Worst = 0;
        Count = 0;
    }
}
#endif

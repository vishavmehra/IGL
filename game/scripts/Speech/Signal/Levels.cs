using System;

namespace IGL.Game.Speech.Signal;

/// <summary>Units shared by all speech code: 16 kHz mono 16-bit PCM, levels in dBFS.</summary>
public static class Levels
{
    public const int SampleRate = 16000;

    // Keeps the logarithm finite: digital silence reads as -100 dB.
    private const double MeanSquareFloor = 1e-10;

    /// <summary>RMS level in dBFS. An empty span reads as silence (-100 dB).</summary>
    public static double Db(ReadOnlySpan<short> pcm)
    {
        double sum = 0;
        foreach (short sample in pcm)
        {
            double value = sample / 32768.0;
            sum += value * value;
        }

        return 10 * Math.Log10(sum / Math.Max(1, pcm.Length) + MeanSquareFloor);
    }
}

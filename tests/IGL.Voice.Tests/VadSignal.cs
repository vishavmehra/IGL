namespace IGL.Voice.Tests;

/// <summary>Synthetic 16 kHz audio at exact levels, so no test needs a recording.</summary>
internal static class VadSignal
{
    public const int Frame = 320;

    /// <summary>A square wave: its level is exactly its amplitude in dBFS.</summary>
    public static short[] At(double db, int samples)
    {
        var amplitude = (short)Math.Round(32767 * Math.Pow(10, db / 20));
        var pcm = new short[samples];
        for (int i = 0; i < samples; i++)
        {
            pcm[i] = i % 2 == 0 ? amplitude : (short)-amplitude;
        }

        return pcm;
    }

    public static short[] Join(params short[][] parts) => parts.SelectMany(p => p).ToArray();
}

using System;

namespace IGL.Game.Speech.Engine;

/// <summary>
/// Makes a copy of a recorded call pleasant to hear: silence trimmed, edges faded, quiet voices raised.
/// </summary>
public static class ReplayClipPrep
{
    private const int FrameSamples = 160;    // 10 ms at 16 kHz: fine enough to find where speech starts
    private const int MarginSamples = 1920;  // 120 ms kept around speech so soft consonants survive
    private const int FadeSamples = 128;     // 8 ms: removes the click without being heard as a fade
    private const int SilenceFloor = 200;    // about -44 dBFS: never counted as speech
    private const int SilenceRatio = 20;     // also silent if 26 dB under the clip's own peak
    private const int TargetPeak = 26214;    // 80% of full scale: clear on booth speakers, with headroom
    private const double MaxGain = 6.0;      // about +16 dB; more would mostly raise the hall noise

    /// <summary>A new array; empty when there is nothing louder than silence.</summary>
    public static short[] Prepare(ReadOnlySpan<short> pcm)
    {
        int peak = Peak(pcm);
        int threshold = Math.Max(SilenceFloor, peak / SilenceRatio);
        int first = -1;
        int end = 0;
        for (int i = 0; i < pcm.Length; i += FrameSamples)
        {
            int length = Math.Min(FrameSamples, pcm.Length - i);
            if (Peak(pcm.Slice(i, length)) >= threshold)
            {
                first = first < 0 ? i : first;
                end = i + length;
            }
        }

        if (first < 0)
        {
            return Array.Empty<short>();
        }

        first = Math.Max(0, first - MarginSamples);
        end = Math.Min(pcm.Length, end + MarginSamples);
        short[] clip = pcm[first..end].ToArray();

        // Only ever raises. The gain keeps the loudest sample at or under the target, so no clipping.
        double gain = Math.Max(1.0, Math.Min(MaxGain, (double)TargetPeak / peak));
        int fade = Math.Min(FadeSamples, clip.Length / 2);
        for (int i = 0; i < clip.Length; i++)
        {
            int edge = Math.Min(i, clip.Length - 1 - i);
            double ramp = edge < fade ? (double)edge / fade : 1.0;
            clip[i] = (short)Math.Round(clip[i] * gain * ramp);
        }

        return clip;
    }

    private static int Peak(ReadOnlySpan<short> pcm)
    {
        int peak = 0;
        foreach (short s in pcm)
        {
            peak = Math.Max(peak, Math.Abs((int)s));
        }

        return peak;
    }
}

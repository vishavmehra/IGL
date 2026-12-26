using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public class SignalTests
{
    private static float[] Tone(int rate, double hz, double seconds, double amplitude = 0.5)
    {
        var tone = new float[(int)(rate * seconds)];
        for (int i = 0; i < tone.Length; i++)
            tone[i] = (float)(amplitude * Math.Sin(2 * Math.PI * hz * i / rate));
        return tone;
    }

    // Skips the first 50 ms, where the filter is still filling.
    private static short[] Settled(short[] pcm) => pcm[800..];

    private static short[] Filled(int length, short value)
    {
        var pcm = new short[length];
        Array.Fill(pcm, value);
        return pcm;
    }

    [Fact]
    public void Level_EmptyAndSilence_AreTheFloor()
    {
        Assert.Equal(-100, Levels.Db(Array.Empty<short>()), 6);
        Assert.Equal(-100, Levels.Db(new short[320]), 6);
    }

    [Fact]
    public void Level_FullScaleSquare_IsZero()
        => Assert.Equal(0, Levels.Db(Filled(320, short.MinValue)), 6);

    [Theory]
    [InlineData(8000, 1000)]
    [InlineData(16000, 1000)]
    [InlineData(22050, 3000)]
    [InlineData(44100, 440)]
    [InlineData(44100, 5000)]
    [InlineData(48000, 1000)]
    [InlineData(48000, 5500)]
    [InlineData(96000, 3000)]
    public void Resampler_Tone_KeepsFrequencyAndLevel(int rate, double hz)
    {
        short[] output = new Resampler(rate).Push(Tone(rate, hz, 1));

        // Compare with the ideal tone sample by sample: covers frequency, level and timing.
        double worst = 0;
        for (int i = 800; i < output.Length; i++)
            worst = Math.Max(worst, Math.Abs(output[i] / 32767.0 - 0.5 * Math.Sin(2 * Math.PI * hz * i / 16000)));
        Assert.True(worst < 0.005, $"worst error {worst}");
    }

    [Theory]
    [InlineData(44100, 8500)]
    [InlineData(44100, 12000)]
    [InlineData(48000, 9000)]
    [InlineData(48000, 20000)]
    [InlineData(96000, 10000)]
    [InlineData(96000, 40000)]
    public void Resampler_ToneAbove8k_IsStronglyAttenuated(int rate, double hz)
    {
        short[] output = new Resampler(rate).Push(Tone(rate, hz, 1));

        // Input is about -9 dB.
        Assert.True(Levels.Db(Settled(output)) < -60, $"{Levels.Db(Settled(output))} dB");
    }

    [Theory]
    [InlineData(8000)]
    [InlineData(16000)]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    public void Resampler_ChunkSizes_DoNotChangeOutput(int rate)
    {
        float[] input = Tone(rate, 700, 1);
        short[] whole = new Resampler(rate).Push(input);
        var resampler = new Resampler(rate);
        var random = new Random(1);
        var pieces = new List<short>();
        for (int at = 0; at < input.Length;)
        {
            int size = Math.Min(input.Length - at, random.Next(0, random.Next(2) == 0 ? 8 : 9000));
            pieces.AddRange(resampler.Push(input.AsSpan(at, size)));
            at += size;
        }

        Assert.Equal(whole, pieces);
    }

    [Theory]
    [InlineData(8000)]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    public void Resampler_NinetySeconds_DoesNotDrift(int rate)
    {
        var resampler = new Resampler(rate);
        var frame = new float[rate / 60 + 1];
        long total = 90L * rate, produced = 0;
        for (long at = 0; at < total;)
        {
            int size = (int)Math.Min(frame.Length, total - at);
            produced += resampler.Push(frame.AsSpan(0, size)).Length;
            at += size;
        }

        // Only the filter's look-ahead (at most 2 ms) is still held back.
        Assert.InRange(produced, 90 * 16000 - 32, 90 * 16000);
    }

    [Fact]
    public void Resampler_ReusedOutput_MatchesPushAndAllocatesNothingPerFrame()
    {
        float[] frame = Tone(48000, 700, 0.02);
        var copying = new Resampler(48000);
        var reusing = new Resampler(48000);
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(copying.Push(frame), reusing.PushReused(frame).ToArray());
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        int produced = 0;
        for (int i = 0; i < 1000; i++)
        {
            produced += reusing.PushReused(frame).Length;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1000 * 320, produced);
    }

    [Fact]
    public void Resampler_BadSamples_DoNotCrashOrPoisonLaterOutput()
    {
        var resampler = new Resampler(48000);
        resampler.Push(new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e30f, -1e30f });
        resampler.Push(new float[4800]);

        short[] later = resampler.Push(new float[4800]);

        Assert.NotEmpty(later);
        Assert.All(later, sample => Assert.Equal(0, sample));
    }

    [Fact]
    public void Resampler_OverRangeInput_SaturatesWithoutWrapping()
    {
        var loud = new float[4800];
        Array.Fill(loud, 3f);

        short[] output = new Resampler(48000).Push(loud);

        Assert.All(output[100..], sample => Assert.InRange(sample, (short)32700, short.MaxValue));
    }

    [Fact]
    public void Resampler_Reset_StartsOver()
    {
        float[] input = Tone(44100, 900, 0.2);
        var resampler = new Resampler(44100);
        short[] first = resampler.Push(input);
        resampler.Reset();

        Assert.Equal(first, resampler.Push(input));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-48000)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Resampler_UnusableRate_Throws(double rate)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new Resampler(rate));

    [Fact]
    public void ClipMeter_TripsOnlyAboveTheFraction_ThenClears()
    {
        var meter = new ClipMeter(0.01);   // 32 of the 3200 samples in 200 ms
        meter.Push(Filled(32, short.MaxValue));
        Assert.False(meter.Clipping);

        meter.Push(new short[] { -short.MaxValue });
        Assert.True(meter.Clipping);

        meter.Push(new short[3200 - 33]);
        Assert.True(meter.Clipping);

        meter.Push(new short[1]);          // the oldest full-scale sample leaves the window
        Assert.False(meter.Clipping);
    }

    [Fact]
    public void ClipMeter_JustBelowFullScale_IsNotClipping()
    {
        var meter = new ClipMeter(0.01);
        meter.Push(Filled(6400, short.MaxValue - 1));

        Assert.False(meter.Clipping);
    }

    [Fact]
    public void ClipMeter_Reset_Clears()
    {
        var meter = new ClipMeter(0.01);
        meter.Push(Filled(6400, short.MinValue));
        Assert.True(meter.Clipping);

        meter.Reset();

        Assert.False(meter.Clipping);
        meter.Push(Filled(32, short.MinValue));
        Assert.False(meter.Clipping);
    }
}

using IGL.Core.Config;
using IGL.Game.Speech.Signal;
using static IGL.Voice.Tests.VadSignal;

namespace IGL.Voice.Tests;

public class NoiseCalibratorTests
{
    private const int TwoSeconds = 32000;

    private static NoiseCalibrator Started()
    {
        var calibrator = new NoiseCalibrator(new Balance());
        calibrator.Start();
        return calibrator;
    }

    [Fact]
    public void Has_a_quiet_default_and_ignores_audio_before_Start()
    {
        var calibrator = new NoiseCalibrator(new Balance());
        Assert.False(calibrator.Push(At(-10, TwoSeconds)));
        Assert.False(calibrator.Running);
        Assert.False(calibrator.TooLoud);
        Assert.InRange(calibrator.FloorDb, -70, -50);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(333)]
    [InlineData(TwoSeconds)]
    public void Push_returns_true_exactly_once_whatever_the_chunk_size(int chunk)
    {
        var calibrator = Started();
        var pcm = At(-40, TwoSeconds + 1000);
        int completions = 0;
        int consumed = 0;
        for (int i = 0; i < pcm.Length; i += chunk)
        {
            int length = Math.Min(chunk, pcm.Length - i);
            if (calibrator.Push(pcm.AsSpan(i, length)))
            {
                completions++;
                consumed = i + length;
            }
        }

        Assert.Equal(1, completions);
        Assert.InRange(consumed, TwoSeconds, TwoSeconds + chunk - 1);
        Assert.False(calibrator.Running);
        Assert.Equal(-40, calibrator.FloorDb, 1);
    }

    [Fact]
    public void Median_ignores_a_loud_spike()
    {
        var calibrator = Started();
        Assert.True(calibrator.Push(Join(At(-50, 60 * Frame), At(-3, 40 * Frame))));
        Assert.Equal(-50, calibrator.FloorDb, 1);
    }

    [Fact]
    public void Restart_mid_measurement_drops_what_was_heard()
    {
        var calibrator = Started();
        calibrator.Push(At(-10, TwoSeconds - 100));
        calibrator.Start();
        Assert.False(calibrator.Push(At(-45, TwoSeconds - 1)));
        Assert.True(calibrator.Running);
        Assert.True(calibrator.Push(At(-45, 1)));
        Assert.Equal(-45, calibrator.FloorDb, 1);
    }

    [Fact]
    public void Digital_silence_gives_a_finite_floor_that_faint_hiss_cannot_cross()
    {
        var calibrator = Started();
        Assert.True(calibrator.Push(new short[TwoSeconds]));
        Assert.Equal(-70, calibrator.FloorDb, 9);

        var vad = new Vad(new Balance());
        vad.Start(calibrator.FloorDb, 0);
        vad.Push(At(-65, 10 * Frame));
        Assert.Null(vad.OnsetSeconds);
    }

    [Theory]
    [InlineData(-10, true)]
    [InlineData(-30, false)]
    public void TooLoud_follows_the_last_finished_measurement(double level, bool tooLoud)
    {
        var calibrator = Started();
        calibrator.Push(At(level, TwoSeconds));
        Assert.Equal(tooLoud, calibrator.TooLoud);

        // Starting again must not blank the previous result while it measures.
        calibrator.Start();
        Assert.Equal(level, calibrator.FloorDb, 1);
    }
}

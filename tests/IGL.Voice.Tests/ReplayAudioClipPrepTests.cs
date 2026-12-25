using IGL.Game.Speech.Engine;

namespace IGL.Voice.Tests;

public class ReplayAudioClipPrepTests
{
    // 1 s of silence, 0.5 s of square-wave "speech", 1 s of silence.
    private static short[] Burst(short level)
    {
        var pcm = new short[40000];
        for (int i = 16000; i < 24000; i++)
        {
            pcm[i] = (i & 8) == 0 ? level : (short)-level;
        }

        return pcm;
    }

    private static int Peak(short[] pcm) => pcm.Max(s => Math.Abs((int)s));

    [Fact]
    public void Trims_silence_but_keeps_a_margin()
    {
        short[] clip = ReplayClipPrep.Prepare(Burst(10000));

        Assert.Equal(8000 + 2 * 1920, clip.Length);
        Assert.All(clip.Take(1920), s => Assert.Equal(0, s));
    }

    [Fact]
    public void Fades_the_edges_and_leaves_the_input_alone()
    {
        var loud = new short[1600];
        Array.Fill(loud, (short)30000);

        short[] clip = ReplayClipPrep.Prepare(loud);

        Assert.Equal(0, clip[0]);
        Assert.Equal(0, clip[^1]);
        Assert.Equal(30000, clip[800]); // already loud: never turned down
        Assert.Equal(30000, loud[0]);
    }

    [Theory]
    [InlineData(1000, 6000)]   // gain cap of 6
    [InlineData(10000, 26214)] // raised to the target, under full scale
    public void Raises_quiet_voices_with_a_capped_gain(short level, int expectedPeak) =>
        Assert.Equal(expectedPeak, Peak(ReplayClipPrep.Prepare(Burst(level))));

    [Fact]
    public void Full_scale_input_does_not_wrap()
    {
        var pcm = new short[1600];
        Array.Fill(pcm, short.MinValue);

        Assert.Equal(short.MinValue, ReplayClipPrep.Prepare(pcm)[800]);
    }

    [Fact]
    public void Silent_or_empty_clips_come_back_empty()
    {
        Assert.Empty(ReplayClipPrep.Prepare(new short[16000]));
        Assert.Empty(ReplayClipPrep.Prepare(Burst(150)));
        Assert.Empty(ReplayClipPrep.Prepare(Array.Empty<short>()));
    }
}

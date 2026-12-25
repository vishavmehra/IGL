using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public class MicWatchTests
{
    private const int Block = 800;

    private static MicFault Sound(MicWatch w, double at) => w.Update(at, Block, signal: true, namedDevice: true);

    private static MicFault Zeros(MicWatch w, double at) => w.Update(at, Block, signal: false, namedDevice: true);

    private static MicFault Nothing(MicWatch w, double at) => w.Update(at, 0, signal: false, namedDevice: true);

    [Fact]
    public void Arriving_sound_is_no_fault() => Assert.Equal(MicFault.None, Sound(new MicWatch(10), 10.1));

    [Fact]
    public void No_frames_is_a_fault_only_after_more_than_a_second()
    {
        var w = new MicWatch(10);
        Assert.Equal(MicFault.None, Nothing(w, 11.0));
        Assert.Equal(MicFault.NoFrames, Nothing(w, 11.01));
    }

    [Fact]
    public void Frames_that_stop_later_are_a_fault_and_their_return_clears_it()
    {
        var w = new MicWatch(0);
        Sound(w, 5);
        Assert.Equal(MicFault.NoFrames, Nothing(w, 6.5));
        Assert.Equal(MicFault.None, Sound(w, 7));
    }

    [Fact]
    public void Exact_silence_is_a_fault_after_four_seconds_and_sound_clears_it()
    {
        var w = new MicWatch(0);
        Assert.Equal(MicFault.None, Zeros(w, 0.5));
        Assert.Equal(MicFault.None, Zeros(w, 4.4));
        Assert.Equal(MicFault.DigitalSilence, Zeros(w, 4.5));
        Assert.Equal(MicFault.None, Sound(w, 4.6));
        Assert.Equal(MicFault.None, Zeros(w, 4.7));
    }

    [Fact]
    public void A_long_frame_that_delivers_audio_is_not_a_fault() =>
        Assert.Equal(MicFault.None, Sound(new MicWatch(0), 3));

    [Fact]
    public void Without_a_named_device_it_reports_at_once()
    {
        var w = new MicWatch(0);
        Assert.Equal(MicFault.NoDevice, w.Update(0, 0, signal: false, namedDevice: false));
    }

    [Fact]
    public void Real_sound_outranks_an_empty_device_list()
    {
        var w = new MicWatch(0);
        Assert.Equal(MicFault.None, w.Update(0.1, Block, signal: true, namedDevice: false));
        Assert.Equal(MicFault.NoDevice, w.Update(1.2, 0, signal: false, namedDevice: false));
    }

    [Fact]
    public void Restart_forgets_the_old_device()
    {
        var w = new MicWatch(0);
        Zeros(w, 0);
        Assert.Equal(MicFault.DigitalSilence, Zeros(w, 5));
        w.Restart(5);
        Assert.Equal(MicFault.None, Zeros(w, 5.5));
    }
}

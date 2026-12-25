using IGL.Core.Config;
using IGL.Game.Speech.Signal;
using static IGL.Voice.Tests.VadSignal;

namespace IGL.Voice.Tests;

public class VadTests
{
    private const double Floor = -50;

    private static Vad Started(double floorDb = Floor, double guard = 0)
    {
        var vad = new Vad(new Balance());
        vad.Start(floorDb, guard);
        return vad;
    }

    [Fact]
    public void Onset_is_the_start_of_the_first_qualifying_frame()
    {
        var vad = Started();
        vad.Push(Join(At(Floor, 10 * Frame), At(-20, 2 * Frame)));
        Assert.Null(vad.OnsetSeconds);

        vad.Push(At(-20, Frame));
        Assert.Equal(0.2, vad.OnsetSeconds!.Value, 9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Short_clicks_are_rejected(int frames)
    {
        var vad = Started();
        for (int i = 0; i < 5; i++)
        {
            vad.Push(Join(At(-10, frames * Frame), At(Floor, Frame)));
        }

        Assert.Null(vad.OnsetSeconds);
    }

    [Fact]
    public void Guard_audio_is_ignored_but_still_counted_in_the_onset()
    {
        var vad = Started(guard: 0.04);
        vad.Push(At(-20, 640 + 2 * Frame));
        Assert.Null(vad.OnsetSeconds);

        vad.Push(At(-20, Frame));
        Assert.Equal(0.04, vad.OnsetSeconds!.Value, 9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(319)]
    [InlineData(321)]
    [InlineData(100000)]
    public void Chunk_size_does_not_change_the_result(int chunk)
    {
        var vad = Started(guard: 0.04);
        var pcm = Join(At(Floor, 640 + 5 * Frame), At(-20, 4 * Frame));
        for (int i = 0; i < pcm.Length; i += chunk)
        {
            vad.Push(pcm.AsSpan(i, Math.Min(chunk, pcm.Length - i)));
        }

        Assert.Equal(0.14, vad.OnsetSeconds!.Value, 9);
    }

    [Theory]
    [InlineData(-30, -16, true)]   // normal room: 14 dB above clears the 12 dB margin
    [InlineData(-19, -5, false)]   // loud room: 14 dB above is under the 18 dB margin
    [InlineData(-19, 0, true)]
    public void A_very_loud_room_needs_the_bigger_margin(double floor, double level, bool heard)
    {
        var vad = Started(floor);
        vad.Push(At(level, 3 * Frame));
        Assert.Equal(heard, vad.OnsetSeconds.HasValue);
    }

    [Fact]
    public void Onset_is_kept_until_the_next_Start_which_forgets_everything()
    {
        var vad = Started();
        vad.Push(At(-20, 3 * Frame));
        vad.Push(Join(At(Floor, Frame), At(-20, 5 * Frame)));
        Assert.Equal(0, vad.OnsetSeconds!.Value, 9);

        // Two loud frames and a part frame must not survive the restart.
        vad.Start(Floor, 0);
        vad.Push(At(-20, 2 * Frame + 100));
        vad.Start(Floor, 0);
        Assert.Null(vad.OnsetSeconds);
        vad.Push(At(-20, 2 * Frame));
        Assert.Null(vad.OnsetSeconds);
        vad.Push(At(-20, Frame));
        Assert.Equal(0, vad.OnsetSeconds!.Value, 9);
    }

    [Fact]
    public void Nothing_is_heard_before_Start()
    {
        var vad = new Vad(new Balance());
        vad.Push(At(-10, 5 * Frame));
        Assert.Null(vad.OnsetSeconds);
    }
}

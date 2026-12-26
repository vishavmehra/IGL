using IGL.Core.Config;
using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public sealed class MicNoticeTests
{
    // 0.1 s steps; returns what is said at the end.
    private static MicSay Run(MicNotices n, double seconds, VoiceReason why, bool held = false, double silent = 0)
    {
        var said = MicSay.Nothing;
        for (var i = 0; i < Math.Round(seconds * 10); i++)
        {
            said = n.Update(0.1, why, held, silent);
        }

        return said;
    }

    [Fact]
    public void The_switch_is_announced_for_four_seconds_and_the_return_shortly()
    {
        var n = new MicNotices();
        Assert.Equal(MicSay.Nothing, Run(n, 1, VoiceReason.None));
        Assert.Equal(MicSay.Off, Run(n, 3.8, VoiceReason.Deaf));
        Assert.Equal(MicSay.Nothing, Run(n, 0.5, VoiceReason.Deaf));
        Assert.Equal(VoiceReason.Deaf, n.Why);
        Assert.Equal(MicSay.Back, Run(n, 2, VoiceReason.None));
        Assert.Equal(MicSay.Nothing, Run(n, 1, VoiceReason.None));
    }

    [Fact]
    public void Holding_the_button_into_silence_is_said_after_a_second_and_a_half()
    {
        var n = new MicNotices();
        Assert.Equal(MicSay.Nothing, Run(n, 1.3, VoiceReason.None, held: true, silent: 9));
        Assert.Equal(MicSay.NoSound, Run(n, 0.4, VoiceReason.None, held: true, silent: 9));
        Assert.Equal(MicSay.Nothing, Run(n, 0.1, VoiceReason.None, held: false, silent: 9));
        Assert.Equal(MicSay.Nothing, Run(n, 1.3, VoiceReason.None, held: true, silent: 9)); // counted anew
    }

    [Fact]
    public void Holding_the_button_while_sound_arrives_says_nothing()
    {
        Assert.Equal(MicSay.Nothing, Run(new MicNotices(), 5, VoiceReason.None, held: true, silent: 0.05));
    }

    [Theory]
    [InlineData(VoiceReason.Deaf)]
    [InlineData(VoiceReason.DeviceGone)]
    [InlineData(VoiceReason.StartupGaveUp)]
    [InlineData(VoiceReason.ModelMissing)]
    public void Every_reason_has_words(VoiceReason why)
    {
        Assert.NotEqual(MicNotices.Title(why), Strings.Get(MicNotices.Title(why)));
        Assert.NotEqual(MicNotices.Advice(why), Strings.Get(MicNotices.Advice(why)));
    }

    [Fact]
    public void The_fallback_names_its_reason_only_for_its_own_keyboard_mode()
    {
        var own = new KeyboardFallback();
        own.Update(false, false, false, VoiceReason.Deaf);
        Assert.Equal(VoiceReason.Deaf, own.Warning);
        own.Update(true, true, idle: false);       // voice is back, the player is mid-session
        Assert.Equal(VoiceReason.Deaf, own.Warning);
        own.Update(true, true, true);
        own.Update(true, false, true);             // seen back in voice mode
        Assert.Equal(VoiceReason.None, own.Warning);

        var staff = new KeyboardFallback();
        staff.Update(false, true, true, VoiceReason.Deaf);
        Assert.Equal(VoiceReason.None, staff.Warning);
    }

    [Fact]
    public void A_loading_stall_is_not_counted_as_silence()
    {
        var w = new DeafWatch(0);
        w.Update(5.5, false);                      // nothing was polled while the scene loaded
        Assert.False(w.Deaf);
        for (var t = 5.6; t < 11; t += 0.1) w.Update(t, false);
        Assert.False(w.Deaf);
        for (var t = 11.0; t < 12; t += 0.1) w.Update(t, false);
        Assert.True(w.Deaf);
    }
}

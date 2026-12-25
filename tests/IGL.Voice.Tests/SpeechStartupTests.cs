using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public class SpeechStartupTests
{
    [Fact]
    public void Loading_until_ready()
    {
        var startup = new SpeechStartup(100);
        startup.Update(110, false);
        Assert.True(startup.Loading);
        Assert.False(startup.GaveUp);

        startup.Update(111, true);
        Assert.False(startup.Loading);
        Assert.False(startup.GaveUp);
    }

    [Fact]
    public void Gives_up_after_twenty_seconds_and_recovers_when_ready()
    {
        var startup = new SpeechStartup(100);
        startup.Update(119.9, false);
        Assert.False(startup.GaveUp);

        startup.Update(120, false);
        Assert.True(startup.GaveUp);
        Assert.False(startup.Loading);

        startup.Update(140, true);
        Assert.False(startup.GaveUp);
        Assert.False(startup.Loading);
    }

    [Fact]
    public void A_later_rebuild_does_not_block_again()
    {
        var startup = new SpeechStartup(0);
        startup.Update(5, true);
        startup.Update(500, false);
        Assert.False(startup.Loading);
        Assert.False(startup.GaveUp);
    }

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, true, false)]   // staff keyboard mode is never blocked
    [InlineData(true, false, false, false)]
    [InlineData(false, false, true, false)]
    public void Blocks_only_a_voice_start_while_loading(bool loading, bool keyboard, bool attract, bool blocked) =>
        Assert.Equal(blocked, SpeechStartup.Blocks(loading, keyboard, attract));
}

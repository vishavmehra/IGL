using IGL.Core.Config;
using IGL.Game.Audio;

namespace IGL.Voice.Tests;

public sealed class LineQueueTests
{
    private readonly LineQueue _queue = new();

    [Theory]
    [InlineData(VoiceEvent.CallCorrect, VoiceEvent.CallWrong)]     // equal
    [InlineData(VoiceEvent.CallCorrect, VoiceEvent.RotateA)]       // order over call
    [InlineData(VoiceEvent.RotateA, VoiceEvent.FriendlyFire)]
    [InlineData(VoiceEvent.FriendlyFire, VoiceEvent.RoundWon)]
    [InlineData(VoiceEvent.RoundWon, VoiceEvent.SessionEnd)]
    public void Equal_or_higher_priority_cuts(VoiceEvent playing, VoiceEvent next)
    {
        Assert.Equal("a", _queue.Offer("a", playing, 1.5, 0));
        Assert.Equal("b", _queue.Offer("b", next, 1, 0.2));
    }

    [Theory]
    [InlineData(VoiceEvent.CallCorrect)]
    [InlineData(VoiceEvent.RotateB)]
    [InlineData(VoiceEvent.FriendlyFire)]
    [InlineData(VoiceEvent.SayAgain)]
    public void Chatter_does_not_cut_the_round_verdict(VoiceEvent chatter)
    {
        _queue.Offer("won", VoiceEvent.RoundWon, 1.5, 0);

        Assert.Null(_queue.Offer("chat", chatter, 1, 0.1));
        Assert.Null(_queue.Update(0.4));
        Assert.Null(_queue.Update(1.6));   // waited more than 0.5 s: dropped, not played late
    }

    [Fact]
    public void Lower_priority_plays_if_the_line_ends_soon_enough()
    {
        _queue.Offer("order", VoiceEvent.RotateA, 1, 0);
        _queue.Offer("call", VoiceEvent.CallCorrect, 1, 0.7);

        Assert.Null(_queue.Update(0.9));
        Assert.Equal("call", _queue.Update(1.05));
        Assert.Null(_queue.Update(1.06));
    }

    [Fact]
    public void Best_waiting_line_is_kept()
    {
        _queue.Offer("won", VoiceEvent.RoundWon, 0.4, 0);
        _queue.Offer("order", VoiceEvent.Hold, 1, 0.1);
        _queue.Offer("again", VoiceEvent.SayAgain, 1, 0.2);

        Assert.Equal("order", _queue.Update(0.45));
    }

    [Fact]
    public void Same_line_is_not_repeated_within_a_short_time()
    {
        _queue.Offer("a", VoiceEvent.CallCorrect, 1, 0);

        Assert.Null(_queue.Offer("a", VoiceEvent.CallCorrect, 1, 1.5));
        Assert.Equal("a", _queue.Offer("a", VoiceEvent.CallCorrect, 1, 3.5));
        Assert.Equal("b", _queue.Offer("b", VoiceEvent.CallCorrect, 1, 3.6));
        Assert.Equal("a", _queue.Offer("a", VoiceEvent.CallCorrect, 1, 3.7));   // not in a row
    }

    [Fact]
    public void Holding_the_talk_button_stops_and_holds_back_teammates()
    {
        _queue.Offer("a", VoiceEvent.RotateA, 1.5, 0);

        Assert.True(_queue.SetDucked(true, 0.1));
        Assert.Null(_queue.Offer("b", VoiceEvent.CallCorrect, 1, 0.2));
        Assert.Null(_queue.Update(0.3));

        Assert.False(_queue.SetDucked(false, 0.4));
        Assert.Equal("b", _queue.Update(0.5));
    }

    [Fact]
    public void A_long_talk_drops_the_held_back_line()
    {
        _queue.SetDucked(true, 0);
        _queue.Offer("a", VoiceEvent.CallCorrect, 1, 0.1);
        _queue.SetDucked(false, 2);

        Assert.Null(_queue.Update(2));
    }

    [Fact]
    public void The_commander_is_not_ducked()
    {
        _queue.Offer("c", VoiceEvent.Attract, 1.5, 0);

        Assert.False(_queue.SetDucked(true, 0.1));
        Assert.Equal("d", _queue.Offer("d", VoiceEvent.Attract, 1, 0.2));
    }

    [Fact]
    public void Nothing_plays_or_waits_while_muted()
    {
        _queue.Offer("won", VoiceEvent.RoundWon, 1, 0);
        _queue.Offer("call", VoiceEvent.CallCorrect, 1, 0.8);
        _queue.SetMuted(true);

        Assert.Null(_queue.Offer("end", VoiceEvent.SessionEnd, 1, 0.9));
        _queue.SetMuted(false);
        Assert.Null(_queue.Update(1.1));
        Assert.Equal("say", _queue.Offer("say", VoiceEvent.SayAgain, 1, 1.2));
    }

    [Fact]
    public void Reset_clears_everything()
    {
        _queue.Offer("a", VoiceEvent.SessionEnd, 2, 0);
        _queue.Offer("b", VoiceEvent.CallCorrect, 1, 0.1);
        _queue.SetDucked(true, 0.2);

        _queue.Reset();

        Assert.Null(_queue.Update(0.3));
        Assert.Equal("a", _queue.Offer("a", VoiceEvent.SayAgain, 1, 0.4));
    }
}

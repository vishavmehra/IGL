using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public sealed class VoiceWatchTests
{
    // Every 0.1 s over (from, to]; returns when a reopen was asked for.
    private static List<double> Run(DeafWatch w, double from, double to, bool sound)
    {
        var reopened = new List<double>();
        for (var i = 1; from + (i * 0.1) <= to + 1e-9; i++)
        {
            if (w.Update(from + (i * 0.1), sound)) reopened.Add(from + (i * 0.1));
        }

        return reopened;
    }

    [Fact]
    public void A_short_silence_is_not_deafness()
    {
        var w = new DeafWatch(0);
        Run(w, 0, 5, sound: false);
        Assert.False(w.Deaf);
    }

    [Fact]
    public void Sustained_silence_is_deafness_until_sound_keeps_coming()
    {
        var w = new DeafWatch(0);
        Run(w, 0, 7, sound: false);
        Assert.True(w.Deaf);
        Run(w, 7, 7.8, sound: true);
        Assert.True(w.Deaf);
        Run(w, 7.8, 8.5, sound: true);
        Assert.False(w.Deaf);
    }

    [Fact]
    public void One_click_from_a_dead_device_does_not_bring_voice_back()
    {
        var w = new DeafWatch(0);
        Run(w, 0, 7, sound: false);
        w.Update(7.1, true);
        Run(w, 7.1, 9, sound: false);
        w.Update(9.1, true);
        Assert.True(w.Deaf);
    }

    [Fact]
    public void A_deaf_stream_is_opened_again_now_and_then()
    {
        var w = new DeafWatch(0);
        var reopened = Run(w, 0, 30, sound: false);
        Assert.Equal(2, reopened.Count);
        Assert.True(w.Deaf);
    }

    [Fact]
    public void A_newly_chosen_device_starts_afresh()
    {
        var w = new DeafWatch(0);
        Run(w, 0, 7, sound: false);
        w.Restart(7);
        Assert.False(w.Deaf);
    }

    [Fact]
    public void Latency_is_measured_from_release_and_may_be_negative()
    {
        var l = new VoiceLatency();
        l.Pressed();
        l.OrderAccepted(0.8);
        l.Moved(1.0);
        Assert.Null(l.Last);
        l.Released(2.0);
        l.Final(2.05);
        Assert.Equal(-1200, l.Last!.OrderMs!.Value, 3);
        Assert.Equal(-1000, l.Last.MoveMs!.Value, 3);
        Assert.Equal(50, l.Last.FinalMs!.Value, 3);
    }

    [Fact]
    public void Percentiles_cover_finished_presses_and_skip_taps()
    {
        var l = new VoiceLatency();
        for (var i = 1; i <= 20; i++)
        {
            l.Pressed();
            l.Released(i);
            l.Final(i + (i / 1000.0));
        }

        l.Pressed();
        l.Released(30); // a tap: nothing came back
        l.Pressed();

        Assert.Equal(20, l.Count(s => s.FinalMs));
        Assert.Equal(10, l.Percentile(s => s.FinalMs, 0.5)!.Value, 3);
        Assert.Equal(19, l.Percentile(s => s.FinalMs, 0.95)!.Value, 3);
        Assert.Null(l.Percentile(s => s.MoveMs, 0.5));
    }

    [Fact]
    public void The_voice_reply_is_the_first_line_after_the_words_were_understood()
    {
        var l = new VoiceLatency();
        l.Pressed();
        l.Released(2.0);
        l.Replied(2.1); // a line that answers nothing yet
        Assert.Null(l.Last!.ReplyMs);
        l.Final(2.2);
        l.Replied(2.3);
        l.Replied(2.9);
        Assert.Equal(300, l.Last!.ReplyMs!.Value, 3);
        l.Pressed();
        Assert.Equal(300, l.Percentile(s => s.ReplyMs, 0.5)!.Value, 3);
        l.Released(5);
        Assert.Null(l.Last!.ReplyMs);
    }

    [Fact]
    public void Movement_without_an_order_is_ignored()
    {
        var l = new VoiceLatency();
        l.Pressed();
        l.Moved(1);
        l.Released(2);
        Assert.Null(l.Last!.MoveMs);
    }
}

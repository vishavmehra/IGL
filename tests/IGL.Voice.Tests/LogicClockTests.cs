using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public class LogicClockTests
{
    private const double Tick = 1.0 / 60;

    // Ticks at 60 a second from wall 100, logic 0, up to and including tick 60.
    private static LogicClock OneSecond()
    {
        var clock = new LogicClock(Tick);
        for (var i = 0; i <= 60; i++) clock.Add(100 + i * Tick, i * Tick);
        return clock;
    }

    [Fact]
    public void With_steady_ticks_it_follows_the_wall() => Assert.Equal(0.505, OneSecond().At(100.505)!.Value, 6);

    // A 500 ms frame: the engine catches up only 8 ticks, so the logic clock loses the rest.
    [Fact]
    public void Speech_before_a_stall_keeps_its_place()
    {
        var clock = OneSecond();
        for (var i = 1; i <= 8; i++) clock.Add(101.5 + i * 1e-4, 1.0 + i * Tick);
        // Counting the wall age back from the logic clock would say 0.33, before this moment was played.
        Assert.Equal(0.9, clock.At(100.9)!.Value, 6);
    }

    // The screen stood still, so no game time passed for the player.
    [Fact]
    public void Speech_during_a_stall_is_the_frame_on_screen()
    {
        var clock = OneSecond();
        clock.Add(101.5, 1.0 + Tick);
        Assert.Equal(1.0 + Tick, clock.At(101.3)!.Value, 6);
    }

    [Fact]
    public void Older_than_the_history_is_the_oldest_tick_and_empty_knows_nothing()
    {
        Assert.Equal(0, OneSecond().At(50)!.Value, 6);
        var clock = OneSecond();
        clock.Clear();
        Assert.Null(clock.At(100.5));
    }

    [Fact]
    public void A_long_session_still_answers_for_the_last_seconds()
    {
        var clock = new LogicClock(Tick);
        for (var i = 0; i <= 100_000; i++) clock.Add(i * Tick, i * Tick);
        var now = 100_000 * Tick;
        Assert.Equal(now - 15, clock.At(now - 15)!.Value, 6);
    }
}

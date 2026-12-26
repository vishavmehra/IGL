using IGL.Core.Config;
using IGL.Game.Views;

namespace IGL.Voice.Tests;

public sealed class InitialsEntryTests
{
    private const double Frame = 1.0 / 60;

    private static InitialsEntry New() => new(3);

    // Holds the button until the slot shows the wanted letter, then lets go. Returns seconds held.
    private static double HoldTo(InitialsEntry e, char want)
    {
        e.Down();
        double held = 0;
        while (e[e.Cursor] != want)
        {
            e.Tick(Frame);
            held += Frame;
            Assert.True(held < 30, "never reached " + want);
        }

        Assert.False(e.Up());
        return held;
    }

    private static bool Tap(InitialsEntry e)
    {
        e.Down();
        e.Tick(0.1);
        return e.Up();
    }

    [Fact]
    public void Short_press_keeps_the_letter_and_moves_on()
    {
        var e = New();
        Assert.False(Tap(e));
        Assert.Equal(1, e.Cursor);
        Assert.Equal("A", e.Text);
    }

    [Fact]
    public void Hold_cycles_and_release_stays_on_the_slot()
    {
        var e = New();
        e.Down();
        Assert.False(e.Tick(InitialsEntry.HoldSeconds - 0.01));
        Assert.True(e.Tick(0.02));
        Assert.Equal('B', e[0]);
        Assert.False(e.Tick(InitialsEntry.SlowStep - 0.01));
        Assert.True(e.Tick(0.02));
        Assert.False(e.Up());
        Assert.Equal(0, e.Cursor);
        Assert.Equal("C", e.Text);
    }

    [Fact]
    public void Cycling_wraps_from_Z_to_A()
    {
        var e = New();
        HoldTo(e, 'Z');
        HoldTo(e, 'A');
        Assert.Equal("A", e.Text);
    }

    [Fact]
    public void A_button_held_from_the_screen_before_does_nothing()
    {
        var e = New();
        Assert.False(e.Tick(5));
        Assert.False(e.Up());
        Assert.Equal(0, e.Cursor);
        Assert.Equal("", e.Text);
    }

    [Fact]
    public void Short_press_on_the_last_slot_saves()
    {
        var e = New();
        Assert.False(Tap(e));
        Assert.False(Tap(e));
        HoldTo(e, 'C');
        Assert.True(Tap(e));
        Assert.Equal("AAC", e.Text);
    }

    [Fact]
    public void Time_out_keeps_cycled_letters_without_a_confirming_press()
    {
        var e = New();
        HoldTo(e, 'J');
        Tap(e);
        HoldTo(e, 'O');
        Assert.Equal("JO", e.Text);   // what the view hands to Core when the timer ends
    }

    [Fact]
    public void A_slow_name_fits_inside_the_time_limit()
    {
        var e = New();
        double used = 0;
        foreach (char ch in "WMV")
        {
            used += HoldTo(e, ch);
            if (e.Cursor < 2)
            {
                Tap(e);
                used += 0.6;   // let go, look, tap
            }
        }

        Assert.Equal("WMV", e.Text);

        // Two seconds left over to read the screen first.
        Assert.True(used + 2 < new Balance().InitialsTimeoutSeconds, $"took {used:F1} s");
    }

    [Fact]
    public void Typing_still_works_and_the_button_adds_no_stray_letter()
    {
        var e = New();
        Assert.True(e.Type('q'));
        Assert.False(e.Type(' '));
        Assert.True(Tap(e));
        Assert.Equal("Q", e.Text);
    }

    [Fact]
    public void Holding_on_a_blank_slot_after_typing_starts_at_A()
    {
        var e = New();
        e.Type('Q');
        HoldTo(e, 'A');
        Assert.Equal("QA", e.Text);
    }
}

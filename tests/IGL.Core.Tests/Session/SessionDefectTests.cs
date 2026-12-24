using System.Globalization;
using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

public sealed class SessionDefectTests
{
    [Fact]
    public void A_typed_score_stays_on_the_keyboard_board_when_staff_leave_keyboard_mode()
    {
        var rig = new Rig();
        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.DriveTo(Phase.RoundLive);
        var reveal = rig.NextReveal().Reveal;
        rig.Send(new KeyboardCall(rig.Now, reveal.Source.Zone, reveal.Source.Count, null));
        rig.RunUntil(Phase.Result);

        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.RunUntil(Phase.Initials);
        rig.Send(new InitialsSubmitted(rig.Now, "KEY"));

        Assert.Single(rig.Store.Data.KeyboardEntries);
        Assert.Empty(rig.Store.Data.Entries);
        Assert.Null(rig.Store.Data.AllTimeBest);

        // The memory of the typed call must not follow the next player.
        rig.RunUntil(Phase.Attract);
        rig.DriveTo(Phase.Initials);
        rig.Send(new InitialsSubmitted(rig.Now, "VOX"));
        Assert.Equal("VOX", Assert.Single(rig.Store.Data.Entries).Initials);
    }

    [Fact]
    public void A_keyboard_session_without_any_call_is_still_a_keyboard_score()
    {
        var rig = new Rig();
        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.DriveTo(Phase.Initials);

        rig.Send(new InitialsSubmitted(rig.Now, "KEY"));

        Assert.Single(rig.Store.Data.KeyboardEntries);
        Assert.Empty(rig.Store.Data.Entries);
    }

    [Fact]
    public void A_press_still_coming_as_round_three_ends_does_not_skip_the_score()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Result);

        rig.Press();
        rig.Tick(0.5);
        rig.Press();
        Assert.Equal(Phase.Result, rig.Phase);

        rig.Tick(0.5);
        rig.Press();
        Assert.Equal(Phase.Replay, rig.Phase);
    }

    [Fact]
    public void Remove_last_after_midnight_leaves_yesterdays_entry_alone()
    {
        Rig rig = SavedThenMidnight();

        rig.Staff(StaffCommandId.RemoveLastEntry);

        Assert.Equal(1, rig.Store.Saves);              // the new day has nothing to remove
        Assert.Equal("ABC", rig.Store.Data.AllTimeBest?.Initials);
    }

    [Fact]
    public void Clear_board_after_midnight_clears_the_new_day()
    {
        Rig rig = SavedThenMidnight();

        rig.Staff(StaffCommandId.ClearBoard);

        Assert.Equal(rig.Day.Today, DateOnly.Parse(rig.Store.Data.Day, CultureInfo.InvariantCulture));
        Assert.Equal("ABC", rig.Store.Data.AllTimeBest?.Initials);
    }

    private static Rig SavedThenMidnight()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Initials);
        rig.Send(new InitialsSubmitted(rig.Now, "ABC"));
        rig.Day.Today = rig.Day.Today.AddDays(1);
        return rig;
    }
}

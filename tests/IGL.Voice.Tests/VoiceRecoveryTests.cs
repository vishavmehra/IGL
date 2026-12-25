using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public sealed class VoiceRecoveryTests
{
    // Calls Update every 0.5 s over [from, to] and reports when it asked for a reopen.
    private static List<double> Run(DeviceRecovery r, double from, double to,
        bool problem, bool anyNamed, bool wanted = true)
    {
        var reopened = new List<double>();
        for (var t = from; t <= to; t += 0.5)
        {
            if (r.Update(t, problem, anyNamed, wanted)) reopened.Add(t);
        }

        return reopened;
    }

    [Fact]
    public void A_briefly_empty_device_list_is_not_a_loss()
    {
        var r = new DeviceRecovery();
        Run(r, 0, 2.5, problem: true, anyNamed: false, wanted: true);
        Assert.False(r.Gone);
        Run(r, 3, 6, problem: false, anyNamed: true);
        Assert.False(r.Gone);
    }

    [Fact]
    public void Unplugged_then_plugged_in_reopens_once()
    {
        var r = new DeviceRecovery();
        Assert.Empty(Run(r, 0, 4, problem: true, anyNamed: false));
        Assert.True(r.Gone);
        Assert.Equal(new[] { 5.5 }, Run(r, 4.5, 10, problem: false, anyNamed: true));
        Assert.False(r.Gone);
    }

    [Fact]
    public void Another_microphone_brings_voice_back_and_the_chosen_one_is_taken_up_later()
    {
        var r = new DeviceRecovery();
        Run(r, 0, 4, problem: true, anyNamed: false, wanted: false);
        Assert.Single(Run(r, 4.5, 8, problem: false, anyNamed: true, wanted: false));
        Assert.False(r.Gone);
        Assert.Single(Run(r, 8.5, 12, problem: false, anyNamed: true, wanted: true));
    }

    [Fact]
    public void The_chosen_microphone_coming_back_is_reopened_while_another_stayed()
    {
        var r = new DeviceRecovery();
        Assert.Empty(Run(r, 0, 5, problem: false, anyNamed: true, wanted: false));
        Assert.False(r.Gone);
        Assert.Single(Run(r, 5.5, 9, problem: false, anyNamed: true, wanted: true));
    }

    [Fact]
    public void Keyboard_mode_that_the_game_chose_is_undone_only_when_idle()
    {
        var f = new KeyboardFallback();
        Assert.True(f.Update(voiceAvailable: false, keyboardMode: false, idle: false));
        Assert.False(f.Update(false, true, false));
        Assert.False(f.Update(true, true, idle: false));
        Assert.True(f.Update(true, true, idle: true));
        Assert.False(f.Update(true, false, true));
        Assert.False(f.Update(true, true, true)); // staff switch it on again: it stays
    }

    [Fact]
    public void Keyboard_mode_chosen_by_staff_is_never_undone()
    {
        var f = new KeyboardFallback();
        Assert.False(f.Update(false, true, true));
        Assert.False(f.Update(true, true, true));
    }

    [Fact]
    public void A_toggle_that_was_lost_is_sent_again()
    {
        var f = new KeyboardFallback();
        f.Update(false, false, true);
        Assert.True(f.Update(true, true, true));
        Assert.True(f.Update(true, true, true));
    }

    [Fact]
    public void Staff_cannot_leave_keyboard_mode_while_voice_is_unavailable()
    {
        var f = new KeyboardFallback();
        Assert.True(f.Update(false, false, true));
        Assert.False(f.Update(false, true, true));
        Assert.True(f.Update(false, false, true));
    }
}

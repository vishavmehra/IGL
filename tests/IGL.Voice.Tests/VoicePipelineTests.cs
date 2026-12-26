using System;
using System.Linq;
using IGL.Game.Speech.Engine;

namespace IGL.Voice.Tests;

public class VoicePipelineTests
{
    private const int Rate = 16000;

    [Fact]
    public void Meters_follow_every_chunk()
    {
        var rig = new Rig();
        rig.Speak(0.3);
        Assert.InRange(rig.Pipeline.LevelDb, -13, -11);
        Assert.False(rig.Pipeline.Clipping);
        rig.Play(0.3, short.MaxValue);
        Assert.True(rig.Pipeline.Clipping);
        rig.Quiet(0.3);
        Assert.False(rig.Pipeline.Clipping);
        Assert.True(rig.Pipeline.LevelDb < -90);
    }

    [Fact]
    public void An_assumed_onset_is_counted_once_per_press()
    {
        var rig = new Rig();
        rig.Press();
        rig.Quiet(0.5);
        rig.Release();
        rig.Quiet(0.5);
        rig.Worker.Final(1, "rotate a");
        rig.Update();
        Assert.Equal(1, rig.Pipeline.AssumedOnsets);

        rig.Press();
        rig.Speak(0.5);
        rig.Release();
        rig.Quiet(0.5);
        rig.Worker.Final(2, "rotate a");
        rig.Update();
        Assert.Equal(1, rig.Pipeline.AssumedOnsets);
    }

    [Fact]
    public void Calibration_reports_the_floor_once_and_starts_nothing()
    {
        var rig = new Rig();
        rig.Pipeline.StartCalibration();
        Assert.True(rig.Pipeline.Calibrating);
        rig.Quiet(0.5);
        rig.Press();
        rig.Speak(0.2); // talking during calibration
        rig.Play(rig.Config.CalibrateSeconds, 30);

        Assert.False(rig.Pipeline.Calibrating);
        var done = Assert.Single(rig.Events.OfType<Calibrated>());
        Assert.Equal(rig.Pipeline.FloorDb, done.FloorDb);
        Assert.Single(rig.Events);
        Assert.Empty(rig.Worker.Calls);

        // Still held: no utterance until the next press.
        rig.Speak(0.3);
        Assert.Empty(rig.Worker.Calls);
        Assert.Empty(rig.Onsets);
        rig.Release();
        rig.Press();
        Assert.Equal(new[] { "begin 1" }, rig.Worker.Calls);
    }

    [Fact]
    public void A_loud_room_is_reported()
    {
        var rig = new Rig();
        rig.Pipeline.StartCalibration();
        rig.Play(rig.Config.CalibrateSeconds, Rig.Loud);
        Assert.True(rig.Pipeline.RoomTooLoud);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(13)]
    [InlineData(20)]
    [InlineData(50)]
    [InlineData(130)]
    [InlineData(200)]
    public void Onset_time_does_not_depend_on_chunk_size(int chunkMs)
    {
        var rig = new Rig(chunkMs);
        rig.Press();
        rig.Quiet(0.2);
        rig.Speak(0.5);
        Assert.Equal(Rig.Start + 0.2, Assert.Single(rig.Onsets).At, 6);

        // Button up, after a pause.
        rig.Release();
        rig.Quiet(2.0);
        var from = rig.Now;
        rig.Speak(0.5);
        Assert.Equal(2, rig.Onsets.Count());
        // Frames start where listening re-armed, not where the voice does: right to within one frame.
        Assert.InRange(rig.Onsets.Last().At, from - 0.02, from + 0.02);
    }

    [Fact]
    public void Audio_from_before_the_press_is_cut_off()
    {
        var rig = new Rig();
        rig.Pipeline.SetTalking(true, Rig.Start + 0.1);
        var chunk = new short[Rate / 5]; // 200 ms: loud before the press, silent after it
        Rig.Tone(Rate / 10, Rig.Loud).CopyTo(chunk, 0);
        rig.Push(chunk);

        Assert.Equal(Rate / 10, rig.Worker.Heard[1].Count);
        Assert.All(rig.Worker.Heard[1], s => Assert.Equal(0, s));
        Assert.Equal(Rate / 10, rig.Replay.Copy(1)!.Length);
        Assert.Empty(rig.Onsets);
    }

    [Fact]
    public void Button_up_raises_one_onset_per_spell_and_keeps_nothing()
    {
        var rig = new Rig();
        rig.Speak(0.3);
        rig.Quiet(0.5); // a pause inside the sentence
        rig.Speak(0.3);
        Assert.Single(rig.Onsets);
        rig.Quiet(1.2);
        rig.Speak(0.3);
        Assert.Equal(2, rig.Onsets.Count());
        Assert.Empty(rig.Worker.Calls);
        Assert.Null(rig.Replay.Copy(0));
        Assert.Null(rig.Replay.Copy(1));
    }

    [Fact]
    public void Release_keeps_listening_for_the_tail_and_then_ends()
    {
        var rig = new Rig();
        rig.Press();
        rig.Speak(0.3);
        rig.Release();
        rig.Speak(0.1);
        Assert.Equal(new[] { "begin 1" }, rig.Worker.Calls);
        rig.Speak(0.3);
        Assert.Equal(new[] { "begin 1", "end 1" }, rig.Worker.Calls);

        var expected = (int)Math.Round((0.3 + rig.Config.VoiceTailSeconds) * Rate);
        Assert.Equal(expected, rig.Worker.Heard[1].Count);
        Assert.Equal(expected, rig.Replay.Copy(1)!.Length);
        Assert.Single(rig.Onsets); // speech running past the release raises no second onset
    }

    [Fact]
    public void The_tail_ends_on_the_clock_even_without_audio()
    {
        var rig = new Rig();
        rig.Press();
        rig.Release();
        rig.Pipeline.Update(rig.Now + rig.Config.VoiceTailSeconds + 0.001);
        Assert.Equal(new[] { "begin 1", "end 1" }, rig.Worker.Calls);
    }

    [Fact]
    public void A_press_during_the_tail_loses_and_doubles_no_audio()
    {
        var rig = new Rig();
        rig.Press();
        rig.Speak(0.3);
        rig.Release();
        rig.Speak(0.04);
        rig.Pipeline.SetTalking(true, rig.Now + 0.02); // pressed while 20 ms are still on the way
        Assert.Equal(new[] { "begin 1", "end 1", "begin 2" }, rig.Worker.Calls);
        rig.Speak(0.3);

        Assert.Equal((int)(0.34 * Rate), rig.Worker.Heard[1].Count);
        Assert.Equal((int)(0.30 * Rate), rig.Worker.Heard[2].Count);
        Assert.Equal((int)(0.30 * Rate), rig.Replay.Copy(2)!.Length);
    }

    [Fact]
    public void A_final_carries_the_onset_of_its_own_utterance()
    {
        var rig = new Rig();
        rig.Press();
        rig.Quiet(0.2);
        rig.Speak(0.3);
        rig.Release();
        rig.Quiet(0.5);
        var second = rig.Now;
        rig.Press();
        rig.Quiet(0.1);
        rig.Speak(0.3);
        rig.Release();
        rig.Quiet(0.5);

        rig.Worker.Final(1, "two mid", 0.8f);
        rig.Worker.Final(2, "one vent", 0.7f);
        rig.Update();

        var phrases = rig.Phrases.ToArray();
        Assert.Equal((1, "two mid", 0.8f), (phrases[0].Utterance, phrases[0].Text, phrases[0].Confidence));
        Assert.Equal((2, "one vent", 0.7f), (phrases[1].Utterance, phrases[1].Text, phrases[1].Confidence));
        Assert.Equal(Rig.Start + 0.2, phrases[0].OnsetAt, 6);
        Assert.Equal(second + 0.1, phrases[1].OnsetAt, 6);
    }

    [Fact]
    public void Without_an_onset_the_press_time_is_estimated()
    {
        var rig = new Rig();
        rig.Press();
        rig.Quiet(0.3);
        rig.Release();
        rig.Quiet(0.3);
        rig.Worker.Final(1, "hold");
        rig.Update();
        Assert.Equal(Rig.Start + rig.Config.NoOnsetSeconds, Assert.Single(rig.Phrases).OnsetAt, 6);
    }

    [Fact]
    public void A_silent_tap_says_nothing_but_unheard_speech_asks_again()
    {
        var rig = new Rig();
        rig.Press();
        rig.Quiet(0.1);
        rig.Release();
        rig.Quiet(0.3);
        rig.Worker.Final(1, "", 0f);
        rig.Update();
        Assert.Empty(rig.Events);

        rig.Press();
        rig.Speak(0.3);
        rig.Release();
        rig.Quiet(0.3);
        rig.Worker.Final(2, "", 0f);
        rig.Update();
        Assert.Equal("", Assert.Single(rig.Phrases).Text);
    }

    [Fact]
    public void A_stable_order_is_sent_early_and_not_repeated()
    {
        var rig = new Rig();
        rig.Press();
        rig.Speak(0.3);
        rig.Worker.Partial(1, "rotate b");
        rig.Speak(0.25);
        Assert.Empty(rig.Phrases);
        rig.Speak(0.1); // the worker sent the partial only once
        var early = Assert.Single(rig.Phrases);
        Assert.Equal(("rotate b", 1f), (early.Text, early.Confidence));
        Assert.Equal(Rig.Start + rig.Config.PttIgnoreMs / 1000.0, early.OnsetAt, 6);

        rig.Release();
        rig.Quiet(0.3);
        rig.Worker.Final(1, "rotate b");
        rig.Update();
        Assert.Single(rig.Phrases);
    }

    [Theory]
    [InlineData("rotate b two b main", "two b main")]
    [InlineData("rotate b [unk]", null)]
    [InlineData("rotate b guys", null)]
    [InlineData("rotate b rotate b", null)]
    [InlineData("rotate b hold", "hold")]
    [InlineData("rotate b [unk] a", null)] // a lone letter stays unrecognised after an early order
    [InlineData("rotate b [unk] two b main", "two b main [unk]")]
    [InlineData("rotate a", "rotate a")] // the recogniser changed its mind
    [InlineData("two mid rotate b", "two mid rotate b")]
    [InlineData("", null)]
    public void After_an_early_order_only_what_is_new_is_passed_on(string final, string? expected)
    {
        var rig = new Rig();
        rig.Press();
        rig.Speak(0.3);
        rig.Worker.Partial(1, "rotate b");
        rig.Speak(0.4);
        rig.Release();
        rig.Quiet(0.3);
        rig.Worker.Final(1, final, 0.6f);
        rig.Update();

        var later = rig.Phrases.Skip(1).ToArray();
        if (expected is null)
        {
            Assert.Empty(later);
            return;
        }
        var phrase = Assert.Single(later);
        Assert.Equal((expected, 0.6f), (phrase.Text, phrase.Confidence));
    }

    [Fact]
    public void Nothing_is_sent_early_after_the_release()
    {
        var rig = new Rig();
        rig.Press();
        rig.Speak(0.3);
        rig.Release();
        rig.Worker.Partial(1, "hold");
        rig.Speak(0.5);
        Assert.Empty(rig.Phrases);
    }

    [Fact]
    public void Flush_drops_everything_and_keeps_the_floor()
    {
        var rig = new Rig();
        rig.Pipeline.StartCalibration();
        rig.Play(rig.Config.CalibrateSeconds, 30);
        var floor = rig.Pipeline.FloorDb;

        rig.Press();
        rig.Speak(0.3);
        rig.Worker.Final(1, "two mid");
        rig.Pipeline.Flush(); // result and onset both still waiting
        rig.Events.Clear();
        rig.Speak(0.5);
        rig.Worker.Final(1, "two mid"); // late answer of a dropped utterance
        rig.Update();

        Assert.Empty(rig.Events);
        Assert.Equal(new[] { "begin 1", "drop" }, rig.Worker.Calls);
        Assert.Null(rig.Replay.Copy(1));
        Assert.Equal(floor, rig.Pipeline.FloorDb);

        rig.Release();
        rig.Press();
        Assert.Equal("begin 2", rig.Worker.Calls.Last());
    }

    [Theory]
    [InlineData((int)WorkerState.Loading)]
    [InlineData((int)WorkerState.Failed)]
    public void A_worker_that_is_not_ready_gets_nothing(int state)
    {
        var rig = new Rig();
        rig.Worker.State = (WorkerState)state;
        rig.Press();
        rig.Speak(1.0);
        rig.Release();
        rig.Quiet(0.5);
        Assert.Empty(rig.Worker.Calls);
        Assert.Empty(rig.Events);
    }

    [Fact]
    public void A_final_for_the_open_utterance_closes_it()
    {
        var rig = new Rig();
        rig.Press();
        rig.Speak(0.3);
        rig.Worker.Final(1, "", 0f); // the watchdog replaced a stuck worker
        rig.Update();
        rig.Speak(0.3);
        rig.Release();
        rig.Quiet(0.5);

        Assert.Equal("", Assert.Single(rig.Phrases).Text);
        Assert.Equal(new[] { "begin 1" }, rig.Worker.Calls);
        Assert.Equal((int)(0.3 * Rate), rig.Replay.Copy(1)!.Length);
        Assert.NotEmpty(rig.Worker.Watched);
    }
}

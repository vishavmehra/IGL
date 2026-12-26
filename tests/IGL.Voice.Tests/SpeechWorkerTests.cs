using IGL.Game.Speech.Engine;

namespace IGL.Voice.Tests;

public class SpeechWorkerTests
{
    private const short Block = FakeRecognizer.Block;
    private const short Throw = FakeRecognizer.Throw;

    private static SpeechResult Final(int u, string text) => new(u, text, text == "" ? 0f : 0.9f, true);

    private static SpeechResult Partial(int u, string text) => new(u, text, 1f, false);

    [Fact]
    public void Utterances_come_out_in_order_with_partials_only_on_change()
    {
        using var h = new Harness();
        h.Say(1, 5, 0, 0, 6);
        h.Say(2);

        Assert.Equal(new[] { Partial(1, "5"), Partial(1, "5 6"), Final(1, "5 6") }, h.Through(1));
        Assert.Equal(Final(2, ""), h.Take());
        Assert.Equal(WorkerState.Ready, h.Worker.State);
        Assert.False(h.Worker.TryTake(out _));
    }

    [Fact]
    public void A_repeated_or_unknown_end_adds_no_final()
    {
        using var h = new Harness();
        h.Say(1);
        h.Worker.End(1);
        h.Worker.End(7);
        h.Say(2);

        Assert.Equal(new[] { Final(1, ""), Final(2, "") }, h.Through(2));
    }

    [Theory]
    [InlineData(true, "a speech library is missing")]
    [InlineData(false, "the speech model did not load")]
    public void A_factory_that_throws_means_failed_and_harmless(bool missingDll, string words)
    {
        using var go = new ManualResetEventSlim();
        using var worker = new SpeechWorker(() =>
        {
            go.Wait(Harness.Timeout);
            throw missingDll ? new DllNotFoundException("vosk") : new InvalidOperationException("bad");
        }, new IGL.Core.Config.Balance());
        worker.Begin(1);
        worker.End(1);
        go.Set();
        Harness.Until(() => worker.State == WorkerState.Failed);

        Assert.Contains(words, worker.Problem);
        worker.Begin(2);
        worker.Audio(new short[] { 1 });
        worker.End(2);
        worker.Watch(0);
        worker.Watch(100);
        Assert.True(worker.TryTake(out var first));
        Assert.True(worker.TryTake(out var second));
        Assert.Equal(new[] { Final(1, ""), Final(2, "") }, new[] { first, second });
        Assert.False(worker.TryTake(out _));
        worker.Drop();
    }

    [Fact]
    public void A_reset_clears_the_recogniser_on_its_own_thread_before_the_next_press()
    {
        using var h = new Harness();
        h.Say(1, 5, 6);
        h.Through(1);
        var fake = h.Recognizer();

        h.Worker.Drop();
        Harness.Until(() => Volatile.Read(ref fake.Purges) == 1);

        Assert.Empty(fake.Held); // cleared at the reset, not at the next press
        Assert.Equal(fake.AcceptThread, fake.PurgeThread);
        Assert.NotEqual(Environment.CurrentManagedThreadId, fake.PurgeThread);
        h.Say(2, 0);
        Assert.Equal(Final(2, ""), h.Take());
        Assert.Equal(new short[] { 0 }, fake.Held.ToArray());
        Assert.Equal(1, fake.Purges); // a press does not pay for it
    }

    [Fact]
    public void A_reset_during_speech_keeps_the_next_press()
    {
        using var h = new Harness(f => f.BlockFinal = true);
        h.Say(1, 5);
        var fake = h.Recognizer();
        Assert.True(fake.Entered.Wait(Harness.Timeout));

        h.Worker.Drop(); // returns at once although the recogniser is busy
        h.Say(2, 7);
        fake.BlockFinal = false;
        fake.Release.Set();

        Assert.Equal(new[] { Partial(2, "7"), Final(2, "7") }, h.Through(2));
        Assert.Equal(1, fake.Purges);
        Assert.Equal(new short[] { 7 }, fake.Held.ToArray());
    }

    [Fact]
    public void Audio_is_wiped_once_it_is_used_or_dropped()
    {
        using var h = new Harness();
        short[] used = { 5 }, held = { Block }, queued = { 7 };
        h.Worker.Begin(1);
        h.Worker.Audio(used);
        h.Worker.Audio(held);
        var fake = h.Recognizer();
        Assert.True(fake.Entered.Wait(Harness.Timeout));
        h.Worker.Audio(queued);

        h.Worker.Drop();
        Assert.Equal(0, queued[0]); // thrown away unheard, wiped at once
        fake.Release.Set();
        Harness.Until(() => Volatile.Read(ref fake.Purges) == 1);

        Assert.Equal(0, used[0]);
        Assert.Equal(0, held[0]);
    }

    [Fact]
    public void Each_restart_of_a_stalled_worker_is_counted_for_the_log()
    {
        using var h = new Harness();
        h.Say(1, Block);
        Assert.True(h.Recognizer().Entered.Wait(Harness.Timeout));
        h.Worker.Watch(0);
        Assert.Equal(0, h.Worker.Restarts);

        h.Worker.Watch(new IGL.Core.Config.Balance().WorkerStallSeconds + 1);

        Assert.Equal(1, h.Worker.Restarts);
    }

    [Fact]
    public void Drop_discards_the_result_being_computed_and_everything_queued()
    {
        using var h = new Harness(f => f.BlockFinal = true);
        h.Say(1, 5);
        var fake = h.Recognizer();
        Assert.True(fake.Entered.Wait(Harness.Timeout));
        h.Say(2, 6);
        h.Worker.Drop();
        h.Worker.End(2);
        fake.BlockFinal = false;
        fake.Release.Set();
        h.Say(3, 7);

        Assert.Equal(new[] { Partial(3, "7"), Final(3, "7") }, h.Through(3));
    }

    [Fact]
    public void Drop_forgets_an_open_utterance_and_its_untaken_results()
    {
        using var h = new Harness();
        h.Worker.Begin(1);
        h.Worker.Audio(new short[] { 5 });
        h.Worker.Audio(new short[] { Block });
        var fake = h.Recognizer();
        Assert.True(fake.Entered.Wait(Harness.Timeout)); // the partial "5" is waiting untaken
        h.Worker.Drop();
        fake.Release.Set();
        h.Worker.Audio(new short[] { 6 });
        h.Worker.End(1);
        h.Say(2);

        Assert.Equal(new[] { Final(2, "") }, h.Through(2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_recogniser_exception_ends_that_utterance_empty_and_recreates_it(bool inFinal)
    {
        var first = true;
        using var h = new Harness(f => { f.ThrowFinal = inFinal && first; first = false; });
        h.Say(1, inFinal ? (short)5 : Throw, 6);
        h.Say(2, 7);

        var results = h.Through(2);
        Assert.Equal(Final(1, ""), Assert.Single(results, r => r.Utterance == 1 && r.IsFinal));
        Assert.Equal(Final(2, "7"), results[^1]);
        Assert.Equal(2, h.Made.Count);
        Assert.True(h.Recognizer(0).Disposed.IsSet);
    }

    [Fact]
    public void It_gives_up_after_too_many_recreations_in_a_row()
    {
        using var h = new Harness();
        for (var u = 1; u <= 4; u++) h.Say(u, Throw);

        for (var u = 1; u <= 4; u++) Assert.Equal(Final(u, ""), h.Take());
        Harness.Until(() => h.Worker.State == WorkerState.Failed);
        Assert.NotNull(h.Worker.Problem);
        Assert.Equal(4, h.Made.Count);
        h.Say(5, 1);
        Assert.Equal(Final(5, ""), h.Take());
    }

    [Fact]
    public void A_success_resets_the_recreation_count()
    {
        using var h = new Harness();
        var u = 0;
        for (var round = 0; round < 3; round++)
        {
            h.Say(++u, Throw);
            h.Say(++u, Throw);
            h.Say(++u, 1);
            Assert.Equal(Final(u, "1"), h.Through(u)[^1]);
        }
        Assert.Equal(WorkerState.Ready, h.Worker.State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_stuck_thread_is_replaced_and_stays_silent_when_it_wakes(bool ended)
    {
        using var h = new Harness();
        h.Worker.Begin(1);
        h.Worker.Audio(new short[] { Block });
        if (ended) h.Worker.End(1);
        var stuck = h.Recognizer();
        Assert.True(stuck.Entered.Wait(Harness.Timeout));

        h.Worker.Watch(10);
        h.Worker.Watch(11.9);
        Assert.False(h.Worker.TryTake(out _));
        h.Worker.Watch(12.1);
        Assert.Equal(Final(1, ""), h.Take());
        h.Worker.End(1);

        h.Say(2, 7);
        Assert.Equal(new[] { Partial(2, "7"), Final(2, "7") }, h.Through(2));
        stuck.Release.Set();
        Assert.True(stuck.Disposed.Wait(Harness.Timeout));
        Assert.False(h.Worker.TryTake(out _));
        Assert.Equal(2, h.Made.Count);
    }

    [Fact]
    public void Loading_the_model_is_not_a_stall()
    {
        using var go = new ManualResetEventSlim();
        var calls = 0;
        using var worker = new SpeechWorker(() =>
        {
            Interlocked.Increment(ref calls);
            go.Wait(Harness.Timeout);
            return new FakeRecognizer();
        }, new IGL.Core.Config.Balance());
        worker.Begin(1);
        worker.End(1);
        worker.Watch(0);
        worker.Watch(100);

        Assert.Equal(WorkerState.Loading, worker.State);
        Assert.False(worker.TryTake(out _));
        go.Set();
        SpeechResult result = default;
        Harness.Until(() => worker.TryTake(out result));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void A_full_backlog_drops_the_oldest_audio_and_keeps_the_final()
    {
        using var h = new Harness();
        h.Worker.Begin(1);
        h.Worker.Audio(new short[] { Block });
        var fake = h.Recognizer();
        Assert.True(fake.Entered.Wait(Harness.Timeout));
        for (short word = 1; word <= 12; word++)
        {
            var second = new short[16000];
            second[0] = word;
            h.Worker.Audio(second);
        }
        h.Worker.End(1);
        fake.Release.Set();

        Assert.Equal("3 4 5 6 7 8 9 10 11 12", h.Through(1)[^1].Text);
    }

    [Fact]
    public void Dispose_returns_while_the_recogniser_is_stuck_and_later_calls_are_harmless()
    {
        var h = new Harness();
        h.Say(1, Block);
        var fake = h.Recognizer();
        Assert.True(fake.Entered.Wait(Harness.Timeout));

        var clock = System.Diagnostics.Stopwatch.StartNew();
        h.Worker.Dispose();
        Assert.True(clock.ElapsedMilliseconds < 5000);
        h.Say(2, 1);
        h.Worker.Watch(100);
        h.Worker.Dispose();
        fake.Release.Set();
        Assert.True(fake.Disposed.Wait(Harness.Timeout));
        Assert.False(h.Worker.TryTake(out _));
    }

    [Fact]
    public void Racing_drops_never_leak_an_old_result_or_repeat_a_final()
    {
        using var h = new Harness();
        for (var i = 0; i < 2000; i++)
        {
            var old = i * 2;
            h.Say(old, 1, 2);
            if (i % 3 == 0) Thread.Yield();
            h.Worker.Drop();
            h.Say(old + 1, 3);
            Assert.Equal(new[] { Partial(old + 1, "3"), Final(old + 1, "3") }, h.Through(old + 1));
        }
        Assert.False(h.Worker.TryTake(out _));
    }
}

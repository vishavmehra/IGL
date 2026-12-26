using System.Collections.Concurrent;
using IGL.Core.Config;
using IGL.Game.Speech.Engine;

namespace IGL.Voice.Tests;

/// <summary>"Hears" the first sample of each chunk as a word, so a test can read what reached it.</summary>
internal sealed class FakeRecognizer : IRecognizer
{
    private readonly List<string> _words = new();

    /// <summary>A chunk or Final that starts with this blocks until Release.</summary>
    public const short Block = -1;
    public const short Throw = -2;

    public readonly ManualResetEventSlim Entered = new();
    public readonly ManualResetEventSlim Release = new();
    public readonly ManualResetEventSlim Disposed = new();
    public bool BlockFinal;
    public bool ThrowFinal;

    /// <summary>What a real library keeps inside it across Reset: every chunk, until Purge.</summary>
    public readonly ConcurrentQueue<short> Held = new();
    public int Purges;
    public int AcceptThread;
    public int PurgeThread;

    public void Reset() => _words.Clear();

    public void Purge()
    {
        _words.Clear();
        Held.Clear();
        PurgeThread = Environment.CurrentManagedThreadId;
        Interlocked.Increment(ref Purges);
    }

    public void Accept(short[] pcm)
    {
        AcceptThread = Environment.CurrentManagedThreadId;
        Held.Enqueue(pcm[0]);
        if (pcm[0] == Throw) throw new InvalidOperationException("boom");
        if (pcm[0] == Block) Wait();
        else if (pcm[0] > 0) _words.Add(pcm[0].ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public string Partial() => string.Join(' ', _words);

    public RecognizedText Final()
    {
        if (BlockFinal) Wait();
        if (ThrowFinal) throw new InvalidOperationException("boom");
        return new RecognizedText(Partial(), _words.Count == 0 ? 0f : 0.9f);
    }

    public void Dispose() => Disposed.Set();

    private void Wait()
    {
        Entered.Set();
        Assert.True(Release.Wait(Harness.Timeout));
    }
}

internal sealed class Harness : IDisposable
{
    public const int Timeout = 10_000;

    public readonly ConcurrentQueue<FakeRecognizer> Made = new();
    public readonly SpeechWorker Worker;

    public Harness(Action<FakeRecognizer>? setup = null)
    {
        Worker = new SpeechWorker(() =>
        {
            var fake = new FakeRecognizer();
            setup?.Invoke(fake);
            Made.Enqueue(fake);
            return fake;
        }, new Balance());
    }

    public FakeRecognizer Recognizer(int index = 0)
    {
        Until(() => Made.Count > index);
        return Made.ElementAt(index);
    }

    public static void Until(Func<bool> done) => Assert.True(SpinWait.SpinUntil(done, Timeout), "timed out");

    public void Say(int utterance, params short[] words)
    {
        Worker.Begin(utterance);
        foreach (var word in words) Worker.Audio(new[] { word });
        Worker.End(utterance);
    }

    public SpeechResult Take()
    {
        SpeechResult result = default;
        Until(() => Worker.TryTake(out result));
        return result;
    }

    /// <summary>Everything up to and including the final of the given utterance.</summary>
    public List<SpeechResult> Through(int utterance)
    {
        var all = new List<SpeechResult>();
        do all.Add(Take());
        while (!(all[^1].IsFinal && all[^1].Utterance == utterance));
        return all;
    }

    public void Dispose()
    {
        foreach (var fake in Made) fake.Release.Set();
        Worker.Dispose();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Config;
using IGL.Game.Speech.Engine;
using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

internal sealed class FakeWorker : ISpeechWorker
{
    private readonly Queue<SpeechResult> _results = new();

    public WorkerState State { get; set; } = WorkerState.Ready;

    public string? Problem => null;

    public List<string> Calls { get; } = new();

    public Dictionary<int, List<short>> Heard { get; } = new();

    public List<double> Watched { get; } = new();

    private int _open;

    public void Begin(int utterance)
    {
        Calls.Add($"begin {utterance}");
        Heard[utterance] = new List<short>();
        _open = utterance;
    }

    public void Audio(short[] pcm)
    {
        Assert.NotEqual(0, _open); // audio must never be queued outside an utterance
        Heard[_open].AddRange(pcm);
    }

    public void End(int utterance)
    {
        Calls.Add($"end {utterance}");
        _open = 0;
    }

    public void Drop()
    {
        Calls.Add("drop");
        _results.Clear();
        _open = 0;
    }

    public bool TryTake(out SpeechResult result) => _results.TryDequeue(out result);

    public void Watch(double now) => Watched.Add(now);

    public void Partial(int utterance, string text) => _results.Enqueue(new(utterance, text, 0f, false));

    public void Final(int utterance, string text, float confidence = 0.9f) =>
        _results.Enqueue(new(utterance, text, confidence, true));
}

/// <summary>A pipeline fed with synthetic audio on a sample-counting clock.</summary>
internal sealed class Rig
{
    public const short Loud = 8000;
    public const double Start = 10.0;

    private long _samples = (long)(Start * Levels.SampleRate);

    public Rig(int chunkMs = 20)
    {
        ChunkMs = chunkMs;
        Replay = new ReplayAudioBuffer(Config.ReplayBufferSeconds);
        Pipeline = new VoicePipeline(Config, Worker, Replay);
    }

    public Balance Config { get; } = new();

    public FakeWorker Worker { get; } = new();

    public ReplayAudioBuffer Replay { get; }

    public VoicePipeline Pipeline { get; }

    public int ChunkMs { get; }

    public double Now => (double)_samples / Levels.SampleRate;

    public List<PipelineEvent> Events { get; } = new();

    public IEnumerable<OnsetHeard> Onsets => Events.OfType<OnsetHeard>();

    public IEnumerable<PhraseHeard> Phrases => Events.OfType<PhraseHeard>();

    public void Press() => Pipeline.SetTalking(true, Now);

    public void Release() => Pipeline.SetTalking(false, Now);

    public void Quiet(double seconds) => Play(seconds, 0);

    public void Speak(double seconds) => Play(seconds, Loud);

    public void Play(double seconds, short amplitude)
    {
        var left = (long)Math.Round(seconds * Levels.SampleRate);
        while (left > 0)
        {
            var length = (int)Math.Min(left, Levels.SampleRate * ChunkMs / 1000);
            left -= length;
            Push(Tone(length, amplitude));
        }
    }

    public void Push(short[] pcm)
    {
        _samples += pcm.Length;
        Pipeline.PushAudio(pcm, Now);
        Update();
    }

    public void Update()
    {
        Pipeline.Update(Now);
        while (Pipeline.TryDequeue(out var e)) Events.Add(e!);
    }

    public static short[] Tone(int length, short amplitude)
    {
        var pcm = new short[length];
        for (var i = 0; i < length; i++) pcm[i] = (i & 1) == 0 ? amplitude : (short)-amplitude;
        return pcm;
    }
}

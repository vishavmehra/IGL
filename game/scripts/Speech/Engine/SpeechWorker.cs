using System;
using IGL.Core.Config;

namespace IGL.Game.Speech.Engine;

/// <summary>Runs the recogniser on its own thread, so the game never waits for it.</summary>
public sealed class SpeechWorker : ISpeechWorker, IDisposable
{
    /// <summary>create is slow (it loads the model) and runs on the worker thread.</summary>
    public SpeechWorker(Func<IRecognizer> create, Balance config) => throw new NotImplementedException();

    public WorkerState State => throw new NotImplementedException();

    public string? Problem => throw new NotImplementedException();

    public void Begin(int utterance) => throw new NotImplementedException();

    public void Audio(short[] pcm) => throw new NotImplementedException();

    public void End(int utterance) => throw new NotImplementedException();

    public void Drop() => throw new NotImplementedException();

    public bool TryTake(out SpeechResult result) => throw new NotImplementedException();

    public void Watch(double now) => throw new NotImplementedException();

    public void Dispose() => throw new NotImplementedException();
}

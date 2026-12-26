namespace IGL.Game.Speech.Engine;

public enum WorkerState { Loading, Ready, Failed }

/// <summary>Text for one utterance. IsFinal arrives exactly once per ended, undropped utterance.</summary>
public readonly record struct SpeechResult(int Utterance, string Text, float Confidence, bool IsFinal);

/// <summary>Called from the main thread; never blocks it.</summary>
public interface ISpeechWorker
{
    WorkerState State { get; }

    /// <summary>Why it failed, for staff.</summary>
    string? Problem { get; }

    void Begin(int utterance);

    /// <summary>The worker takes the array and zeroes it once used or dropped: do not reuse it.</summary>
    void Audio(short[] pcm);

    void End(int utterance);

    /// <summary>Forget all queued audio and results; nothing from before this call may come out later.</summary>
    void Drop();

    bool TryTake(out SpeechResult result);

    /// <summary>
    /// Once per frame. Replaces a worker stuck longer than Balance.WorkerStallSeconds; its open or ended
    /// utterance comes out as an empty final result, so the player hears "say again".
    /// </summary>
    void Watch(double now);
}

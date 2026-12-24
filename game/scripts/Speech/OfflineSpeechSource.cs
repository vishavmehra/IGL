using System;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Speech;

/// <summary>"Voice offline": hears nothing, so the game runs on the keyboard.</summary>
public sealed class OfflineSpeechSource : ISpeechSource
{
    public bool Available => false;

    public IReplayAudioSource? Replay => null;

    public void SetTalking(bool talking)
    {
    }

    public void RestartCalibration()
    {
    }

    public void Flush()
    {
    }

    public bool TryDequeue(out Func<double, InputEvent>? make)
    {
        make = null;
        return false;
    }
}

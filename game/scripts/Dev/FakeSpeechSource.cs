#if DEBUG
using System;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Speech;

namespace IGL.Game.Dev;

/// <summary>Claims voice works, so voice-mode screens can be seen; the automatic player does the talking.</summary>
public sealed class FakeSpeechSource : ISpeechSource
{
    public bool Available => true;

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
#endif

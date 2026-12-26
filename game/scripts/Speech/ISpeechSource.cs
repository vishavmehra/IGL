using System;
using IGL.Core.Session;
using IGL.Game.Speech.Signal;
using IGL.Game.Bridge;

namespace IGL.Game.Speech;

/// <summary>Where spoken input comes from. The microphone and recogniser will sit behind this.</summary>
public interface ISpeechSource
{
    /// <summary>False forces keyboard mode (technical-doc 7.6).</summary>
    bool Available { get; }

    /// <summary>Why not, when Available is false.</summary>
    VoiceReason Unavailable => Available ? VoiceReason.None : VoiceReason.WorkerFailed;

    /// <summary>True while the recogniser is starting and a voice game would hear nothing.</summary>
    bool Loading => false;

    /// <summary>Presses so far whose speech onset had to be assumed (voice-pipeline 4).</summary>
    int AssumedOnsets => 0;

    /// <summary>Null when the source keeps no audio.</summary>
    IReplayAudioSource? Replay { get; }

    /// <summary>Follows the push-to-talk button.</summary>
    void SetTalking(bool talking);

    /// <summary>A second press during Calibrate: measure again. Core sends no event for this.</summary>
    void RestartCalibration();

    /// <summary>After each logic tick, so that what is heard later can be placed on that clock.</summary>
    void Ticked(double wall, double logic) { }

    /// <summary>A reset happened: drop all audio and results not yet dequeued.</summary>
    void Flush();

    /// <summary>
    /// Main thread, once per tick. Each input is stamped by the host's logic clock. Report SpeechOnset
    /// even while the button is up, or the hold-the-button hint never appears.
    /// </summary>
    bool TryDequeue(out Func<double, InputEvent>? make);
}

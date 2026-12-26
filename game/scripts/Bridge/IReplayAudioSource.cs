using Godot;

namespace IGL.Game.Bridge;

/// <summary>The player's own voice for the replay. RAM only; never written to disk.</summary>
public interface IReplayAudioSource
{
    /// <summary>Audio of the utterance that started at this logic time (CallRecord.OnsetAt), or null.</summary>
    AudioStream? ClipFor(double onsetAt);

    /// <summary>False for a typed call or a lost recording: the replay then lets the teammates speak.</summary>
    bool HasClip(double onsetAt);
}

using System;

namespace IGL.Game.Speech.Engine;

/// <summary>
/// The player's voice for the replay: push-to-talk windows of this session only, RAM only, bounded by
/// Balance.ReplayBufferSeconds. Clear overwrites the samples before letting go of them.
/// </summary>
public sealed class ReplayAudioBuffer
{
    public ReplayAudioBuffer(double maxSeconds) => throw new NotImplementedException();

    public void Open(int utterance) => throw new NotImplementedException();

    public void Append(ReadOnlySpan<short> pcm) => throw new NotImplementedException();

    public void Close() => throw new NotImplementedException();

    /// <summary>A copy of one utterance, or null if it was never kept or has been cleared.</summary>
    public short[]? Copy(int utterance) => throw new NotImplementedException();

    public void Clear() => throw new NotImplementedException();
}

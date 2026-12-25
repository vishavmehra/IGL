using System;
using Godot;
using IGL.Game.Bridge;
using IGL.Game.Speech.Engine;

namespace IGL.Game.Speech;

/// <summary>Finds the player's words for a scored call and wraps them as a playable stream.</summary>
public sealed class ReplayAudioSource : IReplayAudioSource
{
    public ReplayAudioSource(ReplayAudioBuffer buffer) => throw new NotImplementedException();

    /// <summary>Links the logic time sent to Core with the utterance that was recorded.</summary>
    public void Link(double onsetAt, int utterance) => throw new NotImplementedException();

    public AudioStream? ClipFor(double onsetAt) => throw new NotImplementedException();

    /// <summary>Also empties any stream handed out, so a stopped player holds no voice.</summary>
    public void Clear() => throw new NotImplementedException();
}

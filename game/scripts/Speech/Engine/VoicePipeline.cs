using System;
using IGL.Core.Config;

namespace IGL.Game.Speech.Engine;

/// <summary>
/// Turns 16 kHz audio, the button and recogniser results into pipeline events. No Godot, no threads, no
/// clock: the caller passes wall-clock seconds, so tests can drive it.
/// </summary>
public sealed class VoicePipeline
{
    public VoicePipeline(Balance config, ISpeechWorker worker, ReplayAudioBuffer replay) => throw new NotImplementedException();

    /// <summary>Room level right now, floor, and warnings, for the meters.</summary>
    public double LevelDb => throw new NotImplementedException();

    public double FloorDb => throw new NotImplementedException();

    public bool Clipping => throw new NotImplementedException();

    public bool RoomTooLoud => throw new NotImplementedException();

    public bool Calibrating => throw new NotImplementedException();

    /// <summary>pcm ended at now.</summary>
    public void PushAudio(short[] pcm, double now) => throw new NotImplementedException();

    public void SetTalking(bool talking, double now) => throw new NotImplementedException();

    public void StartCalibration() => throw new NotImplementedException();

    /// <summary>Once per frame, after PushAudio: timers and recogniser results.</summary>
    public void Update(double now) => throw new NotImplementedException();

    public bool TryDequeue(out PipelineEvent? e) => throw new NotImplementedException();

    /// <summary>Reset between players: drops audio, results, events and the replay. Keeps the noise floor.</summary>
    public void Flush() => throw new NotImplementedException();
}

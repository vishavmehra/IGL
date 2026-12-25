using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Speech;

/// <summary>The live microphone and recogniser. Available turns false for good when either is missing.</summary>
public sealed partial class VoiceSpeechSource : Node, ISpeechSource, IMicMonitor
{
    public void Setup(Balance config, string micDevice) => throw new NotImplementedException();

    public bool Available => throw new NotImplementedException();

    public IReplayAudioSource? Replay => throw new NotImplementedException();

    public bool Working => throw new NotImplementedException();

    public string? Problem => throw new NotImplementedException();

    public string Device => throw new NotImplementedException();

    public IReadOnlyList<string> Devices => throw new NotImplementedException();

    public double LevelDb => throw new NotImplementedException();

    public double FloorDb => throw new NotImplementedException();

    public bool Clipping => throw new NotImplementedException();

    public bool RoomTooLoud => throw new NotImplementedException();

    public string LastHeard => throw new NotImplementedException();

    public void SelectDevice(string device) => throw new NotImplementedException();

    public void SetTalking(bool talking) => throw new NotImplementedException();

    public void RestartCalibration() => throw new NotImplementedException();

    public void Flush() => throw new NotImplementedException();

    public bool TryDequeue(out Func<double, IGL.Core.Session.InputEvent>? make) => throw new NotImplementedException();
}

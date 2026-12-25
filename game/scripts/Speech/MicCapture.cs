using System;
using System.Collections.Generic;
using Godot;

namespace IGL.Game.Speech;

/// <summary>The microphone as mono samples at the device rate. Its bus is muted: we never play it live.</summary>
public sealed partial class MicCapture : Node
{
    public double SampleRate => throw new NotImplementedException();

    public IReadOnlyList<string> Devices => throw new NotImplementedException();

    public string Device => throw new NotImplementedException();

    /// <summary>No microphone, or no frames, or pure digital silence; null when audio arrives.</summary>
    public string? Problem => throw new NotImplementedException();

    /// <summary>Unknown names fall back to "Default".</summary>
    public void Select(string device) => throw new NotImplementedException();

    /// <summary>Everything captured since the last call; empty when there is nothing.</summary>
    public float[] Read() => throw new NotImplementedException();

    /// <summary>Drops audio not yet read.</summary>
    public void Clear() => throw new NotImplementedException();
}

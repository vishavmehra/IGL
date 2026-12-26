using System;
using System.Collections.Generic;

namespace IGL.Game.Speech;

/// <summary>Where the samples come from: the microphone, or a test feed in debug builds.</summary>
public interface IAudioInput
{
    double SampleRate { get; }

    IReadOnlyList<string> Devices { get; }

    string Device { get; }

    /// <summary>Plain words for staff; null when audio arrives.</summary>
    string? Problem { get; }

    /// <summary>Opens (or opens again) a device; unknown names fall back to "Default".</summary>
    void Select(string device);

    /// <summary>
    /// Mono samples since the last call; empty when there are none. Valid only until the next call, so an
    /// input may hand out the same buffer again.
    /// </summary>
    ReadOnlySpan<float> Read();

    /// <summary>Drops audio not yet read.</summary>
    void Clear();
}

using System;

namespace IGL.Game.Speech.Signal;

/// <summary>Streaming resampler: device-rate mono floats to 16 kHz PCM, low-passed below 8 kHz.</summary>
public sealed class Resampler
{
    public Resampler(double inputRate) => throw new NotImplementedException();

    public short[] Push(ReadOnlySpan<float> mono) => throw new NotImplementedException();

    public void Reset() => throw new NotImplementedException();
}

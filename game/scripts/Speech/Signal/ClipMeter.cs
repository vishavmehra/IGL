using System;

namespace IGL.Game.Speech.Signal;

/// <summary>True while more than Balance.ClipFraction of the last 200 ms sits at full scale.</summary>
public sealed class ClipMeter
{
    public ClipMeter(double fraction) => throw new NotImplementedException();

    public bool Clipping => throw new NotImplementedException();

    public void Push(ReadOnlySpan<short> pcm) => throw new NotImplementedException();

    public void Reset() => throw new NotImplementedException();
}

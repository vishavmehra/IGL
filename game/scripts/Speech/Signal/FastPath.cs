using System;

namespace IGL.Game.Speech.Signal;

/// <summary>A complete order heard while the button is still down, stable long enough to act on.</summary>
public sealed class FastPath
{
    public FastPath(double stableSeconds) => throw new NotImplementedException();

    /// <summary>The text to act on, once per utterance; otherwise null.</summary>
    public string? Push(string partial, double now) => throw new NotImplementedException();

    public void Reset() => throw new NotImplementedException();
}

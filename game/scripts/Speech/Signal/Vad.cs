using System;
using IGL.Core.Config;

namespace IGL.Game.Speech.Signal;

/// <summary>Finds when speech starts (voice-pipeline.md 4). Times are seconds of audio since Start.</summary>
public sealed class Vad
{
    public Vad(Balance config) => throw new NotImplementedException();

    /// <summary>Start of the first qualifying frame, once found; kept until the next Start.</summary>
    public double? OnsetSeconds => throw new NotImplementedException();

    /// <summary>Forget everything and listen again. guardSeconds of audio are ignored (button click).</summary>
    public void Start(double floorDb, double guardSeconds) => throw new NotImplementedException();

    public void Push(ReadOnlySpan<short> pcm) => throw new NotImplementedException();
}

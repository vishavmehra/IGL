using System;
using IGL.Game.Speech.Engine;

namespace IGL.Game.Speech.Vosk;

/// <summary>Vosk behind IRecognizer. No Godot here, so tools/speech-eval can use the same code.</summary>
public sealed class VoskEngine : IRecognizer
{
    /// <summary>Slow: loads the model. grammarJson comes from Grammar.Json().</summary>
    public VoskEngine(string modelPath, string grammarJson) => throw new NotImplementedException();

    public void Reset() => throw new NotImplementedException();

    public void Accept(short[] pcm) => throw new NotImplementedException();

    public string Partial() => throw new NotImplementedException();

    public RecognizedText Final() => throw new NotImplementedException();

    public void Dispose() => throw new NotImplementedException();
}

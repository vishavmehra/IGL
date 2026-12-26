using System;

namespace IGL.Game.Speech.Engine;

/// <summary>Confidence is 0..1. Text may contain [unk]; empty means nothing was heard.</summary>
public readonly record struct RecognizedText(string Text, float Confidence);

/// <summary>One recogniser. Used by a single worker thread only.</summary>
public interface IRecognizer : IDisposable
{
    void Reset();

    /// <summary>
    /// Between players: nothing of the audio heard so far may stay, not even in the library's own buffers.
    /// </summary>
    void Purge();

    /// <summary>16 kHz mono PCM.</summary>
    void Accept(short[] pcm);

    /// <summary>All text of this utterance so far, including phrases already closed at a pause.</summary>
    string Partial();

    /// <summary>Ends the utterance and returns all of its text.</summary>
    RecognizedText Final();
}

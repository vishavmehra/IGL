using System;

namespace IGL.Game.Speech.Signal;

/// <summary>Units shared by all speech code: 16 kHz mono 16-bit PCM, levels in dBFS.</summary>
public static class Levels
{
    public const int SampleRate = 16000;

    public static double Db(ReadOnlySpan<short> pcm) => throw new NotImplementedException();
}

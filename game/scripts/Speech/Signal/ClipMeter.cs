using System;

namespace IGL.Game.Speech.Signal;

/// <summary>True while more than Balance.ClipFraction of the last 200 ms sits at full scale.</summary>
public sealed class ClipMeter
{
    // 200 ms: long enough to ignore a single click, short enough for the warning to follow the voice.
    private const int WindowSamples = Levels.SampleRate / 5;

    // Symmetric, so a resampler or driver that stops one short of -32768 still counts.
    private const int FullScale = short.MaxValue;

    private readonly bool[] _window = new bool[WindowSamples];
    private readonly double _limit;
    private int _next;
    private int _clipped;

    public ClipMeter(double fraction) => _limit = fraction * WindowSamples;

    /// <summary>Samples not yet heard count as clean, so the start of a window cannot trip on one peak.</summary>
    public bool Clipping => _clipped > _limit;

    public void Push(ReadOnlySpan<short> pcm)
    {
        foreach (short sample in pcm)
        {
            bool full = sample >= FullScale || sample <= -FullScale;
            if (_window[_next]) _clipped--;
            if (full) _clipped++;
            _window[_next] = full;
            _next = (_next + 1) % WindowSamples;
        }
    }

    public void Reset()
    {
        Array.Clear(_window);
        _next = 0;
        _clipped = 0;
    }
}

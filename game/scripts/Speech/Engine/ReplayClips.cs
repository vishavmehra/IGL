using System;
using System.Collections.Generic;

namespace IGL.Game.Speech.Engine;

/// <summary>
/// Which recording belongs to which scored call. A typed call was never linked, and a linked one may
/// have left the buffer or hold only silence: then there is nothing to play.
/// </summary>
public sealed class ReplayClips
{
    private const double SameOnset = 1e-6; // the same double comes back; this only absorbs rounding

    private readonly ReplayAudioBuffer _buffer;
    private readonly List<(double OnsetAt, int Utterance)> _links = new();

    public ReplayClips(ReplayAudioBuffer buffer) => _buffer = buffer;

    /// <summary>Links the logic time sent to Core with the utterance that was recorded.</summary>
    public void Link(double onsetAt, int utterance) => _links.Add((onsetAt, utterance));

    /// <summary>The recording ready to play, or null. The caller zeroes it after use.</summary>
    public short[]? Take(double onsetAt)
    {
        // Newest first: a repeated onset means the later recording is the current one.
        int i = _links.FindLastIndex(l => Math.Abs(l.OnsetAt - onsetAt) <= SameOnset);
        if (i < 0 || _buffer.Copy(_links[i].Utterance) is not { } raw)
        {
            return null;
        }

        short[] clip = ReplayClipPrep.Prepare(raw);
        Array.Clear(raw);
        return clip.Length == 0 ? null : clip;
    }

    public bool Has(double onsetAt)
    {
        if (Take(onsetAt) is not { } clip)
        {
            return false;
        }

        Array.Clear(clip);
        return true;
    }

    public void Clear()
    {
        _links.Clear();
        _buffer.Clear();
    }
}

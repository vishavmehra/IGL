using System;
using System.Collections.Generic;

namespace IGL.Game.Speech.Engine;

/// <summary>
/// The player's voice for the replay: push-to-talk windows of this session only, RAM only, bounded by
/// Balance.ReplayBufferSeconds. Clear overwrites the samples before letting go of them.
/// </summary>
public sealed class ReplayAudioBuffer
{
    private const int SampleRate = 16000; // what the capture pipeline delivers: 16 kHz mono

    // One allocation for the app's life, so no stale copy of a voice is left behind by resizing.
    private readonly short[] _samples;

    // Oldest first and packed from index 0, so free space is always one block at the end.
    private readonly List<(int Utterance, int Start, int Length)> _kept = new();
    private readonly object _gate = new(); // recording and playback may be on different threads
    private int _used;
    private bool _open; // when true the last entry is the one being recorded

    public ReplayAudioBuffer(double maxSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxSeconds);
        _samples = new short[(int)(maxSeconds * SampleRate)];
    }

    /// <summary>The whole backing store, so tests can prove nothing is left in it.</summary>
    internal ReadOnlySpan<short> Storage => _samples;

    public void Open(int utterance)
    {
        lock (_gate)
        {
            int old = IndexOf(utterance);
            if (old >= 0)
            {
                Remove(old);
            }

            _kept.Add((utterance, _used, 0));
            _open = true;
        }
    }

    public void Append(ReadOnlySpan<short> pcm)
    {
        lock (_gate)
        {
            if (!_open)
            {
                return;
            }

            // Whole older utterances make room; half a call is no use to anyone.
            while (pcm.Length > _samples.Length - _used && _kept.Count > 1)
            {
                Remove(0);
            }

            // Still too long: keep the start, which holds the words of the call.
            int take = Math.Min(pcm.Length, _samples.Length - _used);
            pcm[..take].CopyTo(_samples.AsSpan(_used));
            _used += take;
            var current = _kept[^1];
            _kept[^1] = current with { Length = current.Length + take };
        }
    }

    public void Close()
    {
        lock (_gate)
        {
            _open = false;
        }
    }

    /// <summary>A copy of one utterance, or null if it was never kept or has been cleared.</summary>
    public short[]? Copy(int utterance)
    {
        lock (_gate)
        {
            int i = IndexOf(utterance);
            if (i < 0 || _kept[i].Length == 0)
            {
                return null;
            }

            return _samples.AsSpan(_kept[i].Start, _kept[i].Length).ToArray();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            Array.Clear(_samples);
            _kept.Clear();
            _used = 0;
            _open = false;
        }
    }

    private int IndexOf(int utterance) => _kept.FindIndex(k => k.Utterance == utterance);

    private void Remove(int index)
    {
        var (_, start, length) = _kept[index];
        Array.Copy(_samples, start + length, _samples, start, _used - start - length);
        _used -= length;
        Array.Clear(_samples, _used, length); // dropped speech must not linger past the new end
        _kept.RemoveAt(index);
        for (int i = index; i < _kept.Count; i++)
        {
            _kept[i] = _kept[i] with { Start = _kept[i].Start - length };
        }
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;
using IGL.Game.Bridge;
using IGL.Game.Speech.Engine;

namespace IGL.Game.Speech;

/// <summary>Finds the player's words for a scored call and wraps them as a playable stream.</summary>
public sealed class ReplayAudioSource : IReplayAudioSource
{
    private const int SampleRate = 16000;
    private const double SameOnset = 1e-6; // the same double comes back; this only absorbs rounding

    private readonly ReplayAudioBuffer _buffer;
    private readonly List<(double OnsetAt, int Utterance)> _links = new();
    private readonly List<AudioStreamWav> _handedOut = new();

    public ReplayAudioSource(ReplayAudioBuffer buffer) => _buffer = buffer;

    /// <summary>Links the logic time sent to Core with the utterance that was recorded.</summary>
    public void Link(double onsetAt, int utterance) => _links.Add((onsetAt, utterance));

    public AudioStream? ClipFor(double onsetAt)
    {
        // Newest first: a repeated onset means the later recording is the current one.
        int i = _links.FindLastIndex(l => Math.Abs(l.OnsetAt - onsetAt) <= SameOnset);
        if (i < 0 || _buffer.Copy(_links[i].Utterance) is not { } raw)
        {
            return null;
        }

        short[] clip = ReplayClipPrep.Prepare(raw);
        Array.Clear(raw);
        if (clip.Length == 0)
        {
            return null;
        }

        // 16-bit WAV data is little-endian, as are both target platforms.
        byte[] bytes = MemoryMarshal.AsBytes(clip.AsSpan()).ToArray();
        var stream = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            Stereo = false,
            Data = bytes,
        };

        // Godot holds its own copy now; ours must not wait for the garbage collector.
        Array.Clear(clip);
        Array.Clear(bytes);
        _handedOut.Add(stream);
        return stream;
    }

    /// <summary>Also empties any stream handed out, so a stopped player holds no voice.</summary>
    public void Clear()
    {
        _links.Clear();
        foreach (AudioStreamWav stream in _handedOut)
        {
            // Safe even while playing: Godot 4.7 set_data swaps under the audio server lock and the
            // mixer outputs silence for empty data. There is no in-place write: set_data replaces the
            // native array, so writing zeros first would scrub nothing. The old bytes are freed.
            // VERIFY IN GODOT: reset during an audible replay stops cleanly (needs speakers).
            stream.Data = Array.Empty<byte>();
            stream.Dispose();
        }

        _handedOut.Clear();
        _buffer.Clear();
    }
}

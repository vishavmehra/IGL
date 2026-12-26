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
    private readonly ReplayClips _clips;
    private readonly List<AudioStreamWav> _handedOut = new();

    public ReplayAudioSource(ReplayAudioBuffer buffer) => _clips = new ReplayClips(buffer);

    public void Link(double onsetAt, int utterance) => _clips.Link(onsetAt, utterance);

    public bool HasClip(double onsetAt) => _clips.Has(onsetAt);

    public AudioStream? ClipFor(double onsetAt)
    {
        if (_clips.Take(onsetAt) is not { } clip)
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
        _clips.Clear();
    }
}

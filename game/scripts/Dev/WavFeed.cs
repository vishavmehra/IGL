#if DEBUG
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Voice;
using IGL.Game.Speech;

namespace IGL.Game.Dev;

/// <summary>One clip of the speech evaluation, cut to its speech. Start and End are 16 kHz samples.</summary>
public sealed record WavClip(string File, string Phrase, ParsedUtterance Parsed, short[] Pcm, int Start, int End, bool Nonsense);

/// <summary>
/// Plays recorded clips as if they were the microphone: in real time, at a device rate, over faint room
/// noise. Reads 16 kHz mono 16-bit WAV files listed in expected.tsv. The microphone is never opened.
/// </summary>
public sealed class WavFeed : IAudioInput
{
    private const int ClipRate = 16000;
    private const int Rate = 48000;           // a usual device rate, so the real resampler has work to do
    private const int Up = Rate / ClipRate;
    private const double MaxBacklog = 2.0;    // as much as the capture effect holds
    private const float Noise = 0.0006f;      // about -69 dBFS: a quiet headset
    private const int Frame = 320;            // 20 ms
    private const double SpeechDb = -45;
    private const string Name = "WAV test feed";

    private readonly Queue<float> _queued = new();
    private readonly Random _noise = new(1);
    private double _readAt = Now();
    private double _carry;

    public WavFeed(string folder)
    {
        var balance = new Balance();
        Clips = System.IO.File.ReadAllLines(Path.Combine(folder, "expected.tsv"))
            .Where(line => line.Contains('\t') && !line.StartsWith('#'))
            .Select(line => line.Split('\t'))
            .Select(f => Load(folder, f[0], f[1], balance, f.Length > 2 && f[2] == "nonsense"))
            .ToList();
    }

    public IReadOnlyList<WavClip> Clips { get; }

    /// <summary>Stands for a headset pulled out of the laptop.</summary>
    public bool Unplugged { get; set; }

    /// <summary>Stands for a muted or denied microphone: listed, but exact zeros.</summary>
    public bool Dead { get; set; }

    /// <summary>Wall seconds at which the speech of the last clip starts and ends.</summary>
    public double SpeechStartAt { get; private set; }

    public double SpeechEndAt { get; private set; }

    public bool Playing => _queued.Count > 0;

    public double SampleRate => Rate;

    public IReadOnlyList<string> Devices => Unplugged ? new[] { "Default" } : new[] { "Default", Name };

    public string Device => Unplugged ? "Default" : Name;

    public string? Problem => Unplugged ? "No microphone found. Plug in the headset."
        : Dead ? "Microphone is silent." : null;

    public void Select(string device) => Clear();

    /// <summary>The clip follows the last sample handed out.</summary>
    public void Play(WavClip clip)
    {
        SpeechStartAt = _readAt + (double)clip.Start / ClipRate;
        SpeechEndAt = _readAt + (double)clip.End / ClipRate;
        for (var i = 0; i < clip.Pcm.Length; i++)
        {
            float here = clip.Pcm[i] / 32768f;
            float next = i + 1 < clip.Pcm.Length ? clip.Pcm[i + 1] / 32768f : 0f;
            for (var k = 0; k < Up; k++)
            {
                _queued.Enqueue(here + (next - here) * k / Up);
            }
        }
    }

    public ReadOnlySpan<float> Read()
    {
        var now = Now();
        _carry += Math.Min(now - _readAt, MaxBacklog) * Rate;
        _readAt = now;
        var samples = new float[(int)_carry];
        _carry -= samples.Length;
        if (Unplugged)
        {
            _queued.Clear();
            return Array.Empty<float>();
        }

        if (Dead)
        {
            _queued.Clear();
            return samples;
        }

        for (var i = 0; i < samples.Length; i++)
        {
            var hiss = Noise * (float)(_noise.NextDouble() - 0.5) * 2;
            samples[i] = (_queued.TryDequeue(out var said) ? said : 0f) + hiss;
        }

        return samples;
    }

    public void Clear()
    {
        _queued.Clear();
        _readAt = Now();
        _carry = 0;
    }

    private static double Now() => Time.GetTicksUsec() / 1e6;

    private static WavClip Load(string folder, string file, string phrase, Balance balance, bool nonsense)
    {
        var pcm = ReadPcm(Path.Combine(folder, file));
        int first = -1, end = 0;
        for (var i = 0; i + Frame <= pcm.Length; i += Frame)
        {
            if (IGL.Game.Speech.Signal.Levels.Db(pcm.AsSpan(i, Frame)) > SpeechDb)
            {
                first = first < 0 ? i : first;
                end = i + Frame;
            }
        }

        first = Math.Max(0, first);
        var parsed = CallParser.Parse(phrase == "-" ? "" : phrase, 1f, balance);
        return new WavClip(file, phrase, parsed, pcm, first, end, nonsense);
    }

    // Plain RIFF: walk the chunks to "data". The evaluation set is 16 kHz mono 16-bit, nothing else.
    private static short[] ReadPcm(string path)
    {
        using var reader = new BinaryReader(System.IO.File.OpenRead(path));
        reader.ReadBytes(12);
        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            var id = new string(reader.ReadChars(4));
            var size = reader.ReadInt32();
            if (id == "data")
            {
                var pcm = new short[size / 2];
                Buffer.BlockCopy(reader.ReadBytes(pcm.Length * 2), 0, pcm, 0, pcm.Length * 2);
                return pcm;
            }

            if (id == "fmt ")
            {
                var format = reader.ReadBytes(size + (size & 1));
                if (BitConverter.ToInt16(format, 2) != 1 || BitConverter.ToInt32(format, 4) != ClipRate
                    || BitConverter.ToInt16(format, 14) != 16)
                {
                    throw new InvalidDataException(path + ": not 16 kHz mono 16-bit");
                }
            }
            else
            {
                reader.ReadBytes(size + (size & 1));
            }
        }

        throw new InvalidDataException(path + ": no audio");
    }
}
#endif

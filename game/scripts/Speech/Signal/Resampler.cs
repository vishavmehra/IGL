using System;

namespace IGL.Game.Speech.Signal;

/// <summary>Streaming resampler: device-rate mono floats to 16 kHz PCM, low-passed below 8 kHz.</summary>
public sealed class Resampler
{
    // Pass band edge. With the window length below, everything from about 8.1 kHz up is gone.
    private const double CutoffHz = 7000;

    // For devices slower than 16 kHz the limit is their own Nyquist frequency instead.
    private const double CutoffOfInput = 0.45;

    // Filter reach on each side = inputRate / 800 samples (1.25 ms), so sharpness is the same at any rate.
    private const int HzPerHalfTap = 800;
    private const int MinHalf = 16;

    // Position of output n, in input samples, is n * _num / _den. Integers, so it can never drift.
    private readonly long _num;
    private readonly int _den;
    private readonly int _half;
    private readonly double _cutoff;          // cycles per input sample
    private readonly float[]?[] _phases;      // filter taps per fractional position, built on first use

    private float[] _buffer = new float[4096];
    private short[] _output = new short[4096];
    private int _count;
    private long _first;                      // input index of _buffer[0]
    private long _next;                       // next output number

    /// <summary>inputRate is rounded to whole Hz (audio devices report whole rates).</summary>
    public Resampler(double inputRate)
    {
        if (!(inputRate >= 1000 && inputRate <= 768000))
            throw new ArgumentOutOfRangeException(nameof(inputRate), inputRate, "Unusable sample rate.");

        int rate = (int)Math.Round(inputRate);
        int common = Gcd(rate, Levels.SampleRate);
        _num = rate / common;
        _den = Levels.SampleRate / common;
        _half = Math.Max(MinHalf, (rate + HzPerHalfTap - 1) / HzPerHalfTap);
        _cutoff = Math.Min(CutoffHz, CutoffOfInput * rate) / rate;
        _phases = new float[_den][];
        Reset();
    }

    public short[] Push(ReadOnlySpan<float> mono) => PushReused(mono).ToArray();

    /// <summary>Like Push, but the answer sits in a buffer that the next call overwrites.</summary>
    public ReadOnlySpan<short> PushReused(ReadOnlySpan<float> mono)
    {
        Append(mono);

        // Output n needs input up to n * _num / _den + _half.
        long last = _first + _count - 1 - _half;
        long end = last < 0 ? 0 : ((last + 1) * _den - 1) / _num + 1;
        if (end <= _next) return ReadOnlySpan<short>.Empty;

        int count = (int)(end - _next);
        if (count > _output.Length)
        {
            Array.Clear(_output);   // no copy of a voice is left behind by growing
            _output = new short[Math.Max(_output.Length * 2, count)];
        }

        var output = _output.AsSpan(0, count);
        for (int i = 0; i < output.Length; i++, _next++)
        {
            long position = _next * _num;
            float[] taps = Taps((int)(position % _den));
            int start = (int)(position / _den - _half + 1 - _first);
            double sum = 0;
            for (int k = 0; k < taps.Length; k++) sum += _buffer[start + k] * taps[k];
            output[i] = (short)Math.Clamp(Math.Round(sum * short.MaxValue), short.MinValue, short.MaxValue);
        }

        return output;
    }

    public void Reset()
    {
        // Silence before the first sample, so output 0 lines up with input 0. Old audio is wiped.
        Array.Clear(_buffer);
        Array.Clear(_output);
        _count = _half;
        _first = -_half;
        _next = 0;
    }

    private void Append(ReadOnlySpan<float> mono)
    {
        // Drop what no later output can reach.
        int used = (int)Math.Min(_count, _next * _num / _den - _half + 1 - _first);
        if (used > 0)
        {
            Array.Copy(_buffer, used, _buffer, 0, _count - used);
            _count -= used;
            _first += used;
        }

        if (_count + mono.Length > _buffer.Length)
        {
            var bigger = new float[Math.Max(_buffer.Length * 2, _count + mono.Length)];
            Array.Copy(_buffer, bigger, _count);
            Array.Clear(_buffer);
            _buffer = bigger;
        }

        // A NaN from a faulty driver must not sit in the filter; beyond full scale is full scale.
        foreach (float sample in mono)
            _buffer[_count++] = float.IsNaN(sample) ? 0f : Math.Clamp(sample, -1f, 1f);
    }

    // Blackman-windowed sinc, scaled to unity gain at DC.
    private float[] Taps(int phase)
    {
        if (_phases[phase] is { } cached) return cached;

        var taps = new float[2 * _half];
        double fraction = (double)phase / _den;
        double total = 0;
        for (int k = 0; k < taps.Length; k++)
        {
            double x = k - _half + 1 - fraction;
            double a = 2 * Math.PI * _cutoff * x;
            double sinc = Math.Abs(a) < 1e-9 ? 1 : Math.Sin(a) / a;
            double w = Math.PI * x / _half;
            double value = sinc * (0.42 + 0.5 * Math.Cos(w) + 0.08 * Math.Cos(2 * w));
            taps[k] = (float)value;
            total += value;
        }

        for (int k = 0; k < taps.Length; k++) taps[k] = (float)(taps[k] / total);
        return _phases[phase] = taps;
    }

    private static int Gcd(int a, int b) => b == 0 ? a : Gcd(b, a % b);
}

using System;
using IGL.Core.Config;

namespace IGL.Game.Speech.Signal;

/// <summary>Room noise: median frame level over Balance.CalibrateSeconds of audio.</summary>
public sealed class NoiseCalibrator
{
    // Used until a measurement finishes: an ordinary quiet room on a headset mic.
    private const double DefaultFloorDb = -60;

    // A muted or noise-gated mic delivers digital silence (-100 dB), which would put the threshold so
    // low that any hiss counts as speech. -70 dBFS is about the self-noise of a headset mic.
    private const double MinFloorDb = -70;

    private readonly Balance _config;
    private readonly short[] _frame;
    private readonly double[] _levels;
    private int _filled;
    private int _count;

    public NoiseCalibrator(Balance config)
    {
        _config = config;
        _frame = new short[Levels.SampleRate * config.VadFrameMs / 1000];
        _levels = new double[Math.Max(1, (int)Math.Round(config.CalibrateSeconds * 1000 / config.VadFrameMs))];
    }

    public bool Running { get; private set; }

    /// <summary>Last finished measurement; a quiet-room default before the first one.</summary>
    public double FloorDb { get; private set; } = DefaultFloorDb;

    /// <summary>The floor is above Balance.CalibrationLoudFloorDb.</summary>
    public bool TooLoud => FloorDb > _config.CalibrationLoudFloorDb;

    public void Start()
    {
        _filled = 0;
        _count = 0;
        Running = true;
    }

    /// <summary>True exactly once, when the measurement completes.</summary>
    public bool Push(ReadOnlySpan<short> pcm)
    {
        if (!Running)
        {
            return false;
        }

        while (!pcm.IsEmpty)
        {
            int take = Math.Min(_frame.Length - _filled, pcm.Length);
            pcm[..take].CopyTo(_frame.AsSpan(_filled));
            _filled += take;
            pcm = pcm[take..];
            if (_filled < _frame.Length)
            {
                break;
            }

            _filled = 0;
            _levels[_count++] = FrameDb(_frame);
            if (_count == _levels.Length)
            {
                Finish();
                return true;
            }
        }

        return false;
    }

    private void Finish()
    {
        // Median, not mean: a cough or a shout during calibration must not raise the floor.
        Array.Sort(_levels);
        int mid = _levels.Length / 2;
        double median = _levels.Length % 2 == 1 ? _levels[mid] : (_levels[mid - 1] + _levels[mid]) / 2;
        FloorDb = Math.Max(median, MinFloorDb);
        Running = false;
    }

    // Same formula as Levels.Db (voice-pipeline.md 4).
    private static double FrameDb(ReadOnlySpan<short> pcm)
    {
        double sum = 0;
        foreach (short s in pcm)
        {
            double x = s / 32768.0;
            sum += x * x;
        }

        return 10 * Math.Log10(sum / pcm.Length + 1e-10);
    }
}

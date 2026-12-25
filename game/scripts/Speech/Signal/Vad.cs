using System;
using IGL.Core.Config;

namespace IGL.Game.Speech.Signal;

/// <summary>Finds when speech starts (voice-pipeline.md 4). Times are seconds of audio since Start.</summary>
public sealed class Vad
{
    private readonly Balance _config;

    // One frame, reused: this runs all the time, so Push must not allocate.
    private readonly short[] _frame;

    private bool _listening;
    private double _thresholdDb;
    private int _guardLeft;
    private int _filled;
    private long _frameStart;
    private long _runStart;
    private int _run;

    public Vad(Balance config)
    {
        _config = config;
        _frame = new short[Levels.SampleRate * config.VadFrameMs / 1000];
    }

    /// <summary>Start of the first qualifying frame, once found; kept until the next Start.</summary>
    public double? OnsetSeconds { get; private set; }

    /// <summary>Forget everything and listen again. guardSeconds of audio are ignored (button click).</summary>
    public void Start(double floorDb, double guardSeconds)
    {
        // A very loud room needs a bigger gap, or the hall itself counts as speech.
        double margin = floorDb > _config.CalibrationLoudFloorDb ? _config.VadLoudMarginDb : _config.VadMarginDb;
        _thresholdDb = floorDb + margin;
        _guardLeft = Math.Max(0, (int)Math.Round(guardSeconds * Levels.SampleRate));
        _frameStart = _guardLeft;
        _filled = 0;
        _run = 0;
        _listening = true;
        OnsetSeconds = null;
    }

    public void Push(ReadOnlySpan<short> pcm)
    {
        if (!_listening)
        {
            return;
        }

        int skip = Math.Min(_guardLeft, pcm.Length);
        _guardLeft -= skip;
        pcm = pcm[skip..];

        while (!pcm.IsEmpty)
        {
            int take = Math.Min(_frame.Length - _filled, pcm.Length);
            pcm[..take].CopyTo(_frame.AsSpan(_filled));
            _filled += take;
            pcm = pcm[take..];
            if (_filled < _frame.Length)
            {
                return;
            }

            _filled = 0;
            if (FrameDb(_frame) > _thresholdDb)
            {
                if (_run == 0)
                {
                    _runStart = _frameStart;
                }

                if (++_run >= _config.VadConsecutiveFrames)
                {
                    OnsetSeconds = (double)_runStart / Levels.SampleRate;
                    _listening = false;
                    return;
                }
            }
            else
            {
                _run = 0;
            }

            _frameStart += _frame.Length;
        }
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

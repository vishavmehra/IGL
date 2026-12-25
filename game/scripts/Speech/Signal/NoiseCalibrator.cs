using System;
using IGL.Core.Config;

namespace IGL.Game.Speech.Signal;

/// <summary>Room noise: median frame level over Balance.CalibrateSeconds of audio.</summary>
public sealed class NoiseCalibrator
{
    public NoiseCalibrator(Balance config) => throw new NotImplementedException();

    public bool Running => throw new NotImplementedException();

    /// <summary>Last finished measurement; a quiet-room default before the first one.</summary>
    public double FloorDb => throw new NotImplementedException();

    /// <summary>The floor is above Balance.CalibrationLoudFloorDb.</summary>
    public bool TooLoud => throw new NotImplementedException();

    public void Start() => throw new NotImplementedException();

    /// <summary>True exactly once, when the measurement completes.</summary>
    public bool Push(ReadOnlySpan<short> pcm) => throw new NotImplementedException();
}

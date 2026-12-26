using System.Collections.Generic;

namespace IGL.Game.Speech;

/// <summary>Live microphone facts for the staff mic test and the HUD meter. Never exposes audio.</summary>
public interface IMicMonitor
{
    /// <summary>Audio is arriving and the recogniser is ready.</summary>
    bool Working { get; }

    /// <summary>Plain words for staff ("no microphone found"); null when all is well.</summary>
    string? Problem { get; }

    string Device { get; }

    IReadOnlyList<string> Devices { get; }

    double LevelDb { get; }

    /// <summary>Seconds since the last sample that was not exact zero.</summary>
    double SilentSeconds => 0;

    double FloorDb { get; }

    bool Clipping { get; }

    bool RoomTooLoud { get; }

    /// <summary>Text of the last utterance, for the mic test; cleared on reset.</summary>
    string LastHeard { get; }

    void SelectDevice(string device);
}

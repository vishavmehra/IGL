using System;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Bridge;

/// <summary>What a view may ask of the game.</summary>
public interface IGameHost
{
    ArenaGraph Arena { get; }

    Balance Config { get; }

    /// <summary>Queues an input for the next tick. make receives the current logic time.</summary>
    void Send(Func<double, InputEvent> make);

    /// <summary>A copy as last loaded or saved; changing it has no effect.</summary>
    LeaderboardData Board { get; }

    bool VoiceAvailable { get; }

    /// <summary>Why the game chose the keyboard by itself; None when voice or staff decide.</summary>
    VoiceReason VoiceWarning => VoiceReason.None;

    /// <summary>True while the button is off because speech is still starting.</summary>
    bool VoiceLoading => false;

    int AssumedOnsets => 0;

    /// <summary>Why the board is not being saved normally, for staff; null when all is well.</summary>
    string? StorageProblem { get; }

    /// <summary>Null when no recorded audio exists.</summary>
    IReplayAudioSource? ReplayAudio { get; }
}

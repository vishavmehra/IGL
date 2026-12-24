using System;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;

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

    /// <summary>Null when no recorded audio exists.</summary>
    IReplayAudioSource? ReplayAudio { get; }
}

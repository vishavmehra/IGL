using System.Collections.Generic;
using Godot;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Audio;

/// <summary>One-shot sounds for events. A missing file is silent.</summary>
public sealed partial class SfxPlayer : Node, IGameView
{
    private const float DuckDb = -8f;   // technical-doc 7.4: the player must hear themselves think

    private const string Ping = "s01_reveal_ping";
    private const string Correct = "s02_call_correct";
    private const string Wrong = "s03_call_wrong";
    private const string Whoosh = "s04_squad_whoosh";
    private const string Win = "s05_round_win";
    private const string Lose = "s06_round_lose";

    private readonly Dictionary<string, AudioStreamPlayer> _players = new();

    public void Bind(IGameHost host)
    {
        foreach (var name in new[] { Ping, Correct, Wrong, Whoosh, Win, Lose })
        {
            var path = $"res://audio/sfx/{name}.wav";
            if (ResourceLoader.Exists(path))
            {
                var player = new AudioStreamPlayer { Stream = GD.Load<AudioStream>(path), MaxPolyphony = 4 };
                AddChild(player);
                _players[name] = player;
            }
        }
    }

    public void SetDucked(bool ducked)
    {
        foreach (var player in _players.Values)
        {
            player.VolumeDb = ducked ? DuckDb : 0f;
        }
    }

    public void OnEvent(GameEvent e)
    {
        var name = e switch
        {
            RevealShown => Ping,
            CallScored { Record.Verdict: CallVerdict.Correct or CallVerdict.Adjacent } => Correct,
            CallScored => Wrong,
            OrderAccepted => Whoosh,
            RoundEnded ended => ended.Won ? Win : Lose,
            _ => null,
        };
        if (name is not null && _players.TryGetValue(name, out var player))
        {
            player.Play();
        }
    }

    public void Refresh(SessionView view)
    {
    }
}

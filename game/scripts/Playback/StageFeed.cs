using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Stage;
using IGL.Game.Views;

namespace IGL.Game.Playback;

/// <summary>
/// Stands between the host and the arena views and HUD: they read the same events and SessionView as
/// ever, but during Replay and Attract those come from a recording. It also plays the player's words.
/// </summary>
public sealed partial class StageFeed : Node, IGameView
{
    private readonly List<GameEvent> _live = new();
    private readonly IGameView[] _stage;
    private readonly IGameView? _hud;
    private readonly Func<IReplayAudioSource?> _audio;
    private readonly Action<GameEvent> _announce;
    private readonly Action _replayEnded;
    private readonly AudioStreamPlayer _voice = new();
    private PlaybackFeed _feed = null!;
    private bool _failed;

    public StageFeed(IGameView[] stage, IGameView? hud, Func<IReplayAudioSource?> audio, Action<GameEvent> announce,
                     Action replayEnded)
    {
        _stage = stage;
        _hud = hud;
        _audio = audio;
        _announce = announce;
        _replayEnded = replayEnded;
    }

    public override void _Ready() => AddChild(_voice);

    public void Bind(IGameHost host)
    {
        _feed = new PlaybackFeed(host.Arena, host.Config, onsetAt => _audio()?.HasClip(onsetAt) ?? false);
        foreach (var view in _stage)
        {
            view.Bind(host);
        }

        _hud?.Bind(host);
    }

    public void OnEvent(GameEvent e) => _live.Add(e);

    public void Refresh(SessionView view)
    {
        var before = _feed.Source;
        _feed.Step(_live, view, _voice.Playing);
        _live.Clear();

        // Demo frames say RoundLive, so the camera is told it is still the start screen.
        SkyStage.Current?.SetMood(_feed.Source == FeedSource.Demo ? StageMood.Attract : null);
        if (_hud is HudView hud)
        {
            hud.Replaying = _feed.Source == FeedSource.Replay;
        }

        if (_feed.Source != before)
        {
            // A visitor's voice stays only as long as the replay that plays it.
            _voice.Stop();
            _voice.Stream = null;
#if DEBUG
            GD.Print($"PLAYBACK {_feed.Source} frames={_feed.Recorder.Frames.Count} events={_feed.Recorder.Events.Count}");
#endif
        }

        foreach (var target in _stage)
        {
            Feed(target, _feed.StageEvents, _feed.StageView);
        }

        if (_hud is not null)
        {
            Feed(_hud, _feed.HudEvents, _feed.HudView);
        }

        foreach (var line in _feed.Announce)
        {
            _announce(line);
        }

        if (_feed.PlayClipOnset is { } onset && _audio()?.ClipFor(onset) is { } clip)
        {
            _voice.Stream = clip;
            _voice.Play();
        }

        if (_hud is HudView speaking)
        {
            speaking.VoicePlaying = _voice.Playing;
        }

        if (_feed.ReplayEnded)
        {
            _replayEnded();
        }
    }

    // One broken view must not take the others with it.
    private void Feed(IGameView target, IReadOnlyList<GameEvent> events, SessionView view)
    {
        try
        {
            foreach (var e in events)
            {
                target.OnEvent(e);
                if (PlaybackFeed.IsClean(e))
                {
                    target.Refresh(PlaybackFeed.Blank(view));
                }
            }

            target.Refresh(view);
        }
        catch (Exception error)
        {
            if (!_failed)
            {
                _failed = true;
                GD.PushError($"{target.GetType().Name} failed: {error}");
            }
        }
    }
}

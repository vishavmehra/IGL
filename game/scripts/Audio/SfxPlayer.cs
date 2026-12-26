using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Audio;

/// <summary>One-shot sounds for events and countdowns. A missing file is silent.</summary>
public sealed partial class SfxPlayer : Node, IGameView
{
    private const float DuckDb = -8f;   // technical-doc 7.4: the player must hear themselves think
    private const float DuckSeconds = 0.1f;   // a jump in level is heard as a click
    private const double CountUpSeconds = 1.2;   // must equal ResultView's, which is private
    private const double CountTickGap = 0.05;   // faster than this the ticks blur into a buzz
    private const int HitCountdownFrom = 3;

    private const string Ping = "s01_reveal_ping";
    private const string Correct = "s02_call_correct";
    private const string Wrong = "s03_call_wrong";
    private const string Whoosh = "s04_squad_whoosh";
    private const string Win = "s05_round_win";
    private const string Lose = "s06_round_lose";
    private const string CountTick = "s08_count_tick";
    private const string Start = "s09_start_confirm";
    private const string HitTick = "s10_hit_tick";
    private const string LastCall = "s12_last_call";
    private const string RoundIntro = "s13_round_intro";
    private const string FirstPlace = "s14_first_place";
    private const double LastCallDelay = 0.2;   // the last reveal pings at the same moment

    // The files share one peak; this is the mix, measured against the teammate lines (loudest 50 ms,
    // A-weighted). The ping allows for the 3 to 6 dB the 2D panner takes off each ear.
    private static readonly (string Name, float GainDb)[] Sounds =
    {
        (Ping, -4.7f), (Correct, -8.4f), (Wrong, -9.3f), (Whoosh, -3.3f), (Win, -8f), (Lose, -3.4f),
        (CountTick, -9.5f), (Start, -8f), (HitTick, -4.3f), (LastCall, -2.8f), (RoundIntro, -5.5f),
        (FirstPlace, -6.9f),
    };

    // The countdown climbs: 3, 2, 1 are A, B and D.
    private static readonly float[] HitPitches = { 1.335f, 1.122f, 1f };

    // A fixed cycle, not random: repeats stop sounding mechanical and every run sounds the same.
    private static readonly float[] Pitches = { 1f, 1.03f, 0.98f, 1.015f, 0.97f };

    private readonly Dictionary<string, (AudioStreamPlayer Player, float GainDb)> _players = new();
    private AudioStreamPlayer2D? _ping;
    private float _pingGainDb;
    private IGameHost? _host;
    private float _duckDb;
    private float _duckTargetDb;
    private int _pitch;
    private int _hitSecond;
    private int? _countTo;
    private int _countShown;
    private double _countElapsed;
    private double _lastCountTick;
    private double _lastCallIn;

    public void Bind(IGameHost host)
    {
        _host = host;
        foreach (var (name, gainDb) in Sounds)
        {
            var path = $"res://audio/sfx/{name}.wav";
            if (!ResourceLoader.Exists(path))
            {
                continue;
            }

            var stream = GD.Load<AudioStream>(path);
            if (name == Ping)
            {
                // Positional only for left and right: distance must not change the loudness.
                // VERIFY IN GODOT: the pan is audible and on the right side (needs headphones).
                _pingGainDb = gainDb;
                _ping = new AudioStreamPlayer2D
                {
                    Stream = stream, VolumeDb = gainDb, MaxPolyphony = 4,
                    Attenuation = 0f, MaxDistance = 100000f, PanningStrength = 2f,
                };
                AddChild(_ping);
            }
            else
            {
                var player = new AudioStreamPlayer { Stream = stream, VolumeDb = gainDb, MaxPolyphony = 4 };
                AddChild(player);
                _players[name] = (player, gainDb);
            }
        }
    }

    public void SetDucked(bool ducked) => _duckTargetDb = ducked ? DuckDb : 0f;

    public void OnEvent(GameEvent e)
    {
        // A reset must not leave a delayed or ringing sound to leak into the next calibration.
        if (e is ResetCompleted or PhaseChanged { To: not Phase.RoundLive })
        {
            _lastCallIn = 0;
        }

        if (e is PhaseChanged { To: Phase.Calibrate })
        {
            Silence(LastCall);
            Silence(RoundIntro);
            Silence(FirstPlace);
        }

        switch (e)
        {
            case RevealShown shown:
                PlayPing(shown.Reveal.Source.Zone);
                break;
            case CallScored { Record.Verdict: CallVerdict.Correct or CallVerdict.Adjacent }:
                PlayVaried(Correct);
                break;
            case CallScored:
                PlayVaried(Wrong);
                break;
            case OrderAccepted:
                PlayVaried(Whoosh);
                break;
            case RoundEnded ended:
                Play(ended.Won ? Win : Lose);
                break;
            // Short enough not to move the median the calibration that follows takes of the room.
            case PhaseChanged { From: Phase.Attract, To: Phase.Calibrate }:
            case PhaseChanged { From: Phase.Briefing, To: Phase.RoundIntro }:
                Play(Start);
                break;
            case PhaseChanged { From: Phase.RoundResolve, To: Phase.RoundIntro }:
                Play(RoundIntro);
                break;
            case LastCallShown:
                _lastCallIn = LastCallDelay;
                break;
            case LeaderboardUpdated { Rank: 1 }:
                Play(FirstPlace);
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        TickTowardsHit(view);

        if (view.Phase != Phase.Result || view.Result is not { } result)
        {
            _countTo = null;
        }
        else if (_countTo is null)
        {
            _countTo = Math.Max(0, result.Total);
            _countShown = 0;
            _countElapsed = 0;
            _lastCountTick = -CountTickGap;
        }
    }

    public override void _Process(double delta)
    {
        if (_duckDb != _duckTargetDb)
        {
            _duckDb = Mathf.MoveToward(_duckDb, _duckTargetDb, (float)delta * -DuckDb / DuckSeconds);
            foreach (var (player, gainDb) in _players.Values)
            {
                player.VolumeDb = gainDb + _duckDb;
            }

            if (_ping is not null)
            {
                _ping.VolumeDb = _pingGainDb + _duckDb;
            }
        }

        TickCountUp(delta);
        if (_lastCallIn > 0 && (_lastCallIn -= delta) <= 0)
        {
            Play(LastCall);
        }
    }

    // The same curve ResultView draws, so a tick is heard exactly when the number moves.
    private void TickCountUp(double delta)
    {
        if (_countTo is not int total || _countShown >= total)
        {
            return;
        }

        _countElapsed += delta;
        float t = (float)Math.Clamp(_countElapsed / CountUpSeconds, 0, 1);
        int shown = (int)Math.Round(total * (1 - MathF.Pow(1 - t, 3)));
        if (shown != _countShown && (_countElapsed - _lastCountTick >= CountTickGap || shown == total))
        {
            _countShown = shown;
            _lastCountTick = _countElapsed;
            Play(CountTick);
        }
    }

    private void TickTowardsHit(SessionView view)
    {
        int second = view.Phase == Phase.RoundLive && view.HitIn is { } hit && hit > 0 && hit <= HitCountdownFrom
            ? (int)Math.Ceiling(hit)
            : 0;
        if (second != 0 && second != _hitSecond && _players.TryGetValue(HitTick, out var tick))
        {
            tick.Player.PitchScale = HitPitches[second - 1];
            tick.Player.Play();
        }

        _hitSecond = second;
    }

    private void PlayPing(ZoneId zone)
    {
        if (_ping is null || _host is null)
        {
            return;
        }

        // Arena units are canvas pixels, and the 2D listener sits at the middle of the canvas.
        var at = _host.Arena.Center(zone);
        _ping.Position = new Vector2((float)at.X, (float)at.Y);
        _ping.PitchScale = NextPitch();
        _ping.Play();
    }

    // PitchScale is per player, so a sound still ringing moves with the new one; the cycle is small enough.
    private void PlayVaried(string name)
    {
        if (_players.TryGetValue(name, out var sound))
        {
            sound.Player.PitchScale = NextPitch();
            sound.Player.Play();
        }
    }

    private void Play(string name)
    {
        if (_players.TryGetValue(name, out var sound))
        {
            sound.Player.Play();
        }
    }

    private void Silence(string name)
    {
        if (_players.TryGetValue(name, out var sound))
        {
            sound.Player.Stop();
        }
    }

    private float NextPitch() => Pitches[_pitch++ % Pitches.Length];
}

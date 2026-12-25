using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using IGL.Core.Rules;
using IGL.Core.Session;

namespace IGL.Game.Boot;

/// <summary>
/// Turns what Core reports about one play into one JSON line. Only counts and numbers are kept: no
/// initials, nothing that was said, no audio.
/// </summary>
public sealed class SessionSummary
{
    private const int Schema = 1;

    private readonly Func<DateTimeOffset> _localTime;
    private Play? _play;

    /// <summary>Running total of assumed speech onsets; a play records how much it grew.</summary>
    public Func<int> AssumedOnsets { get; set; } = () => 0;

    public SessionSummary(Func<DateTimeOffset> localTime) => _localTime = localTime;

    /// <summary>The finished line when this event ended a play, otherwise null.</summary>
    public string? Observe(GameEvent e)
    {
        // Events after a reset are stamped on a new clock that starts at 0, so time only moves forward.
        if (_play is not null)
        {
            _play.Now = Math.Max(_play.Now, e.At);
        }

        switch (e)
        {
            case PhaseChanged { From: Phase.Attract, To: not Phase.Attract } start:
                _play = new Play { Time = _localTime(), StartedAt = start.At, Now = start.At, Phase = start.To, AssumedBefore = AssumedOnsets() };
                break;
            case PhaseChanged { To: Phase.Reset or Phase.Attract } end when _play is not null:
                _play.Phase = end.From;
                return Close();
            case PhaseChanged change when _play is not null:
                _play.Phase = change.To;
                break;
            case ResetCompleted:
                return Close();
            case UtteranceHeard heard when _play is not null:
                _play.Heard++;
                if (!heard.Utterance.Unrecognised)
                {
                    _play.Recognised++;
                }

                break;
            // The same calls that can set the fastest reaction: a wrong one answered nothing.
            case CallScored { Record.Verdict: CallVerdict.Correct or CallVerdict.Adjacent } call when _play is not null:
                _play.Reactions++;
                _play.ReactionSum += call.Record.ReactionSec;
                break;
            case RoundEnded round when _play is not null:
                _play.RoundWins.Add(round.Won);   // rounds end in order, so index 0 is round 1
                break;
            case SessionResult result when _play is not null:
                _play.Finished = true;
                _play.Score = result.Score.Total;
                break;
        }

        return null;
    }

    public void Observe(SessionView view)
    {
        if (_play is null || view.Phase == Phase.Attract)
        {
            return;
        }

        _play.Now = Math.Max(_play.Now, view.Now);
        _play.Keyboard |= view.KeyboardMode;          // one typed play must not count as a voice play
        _play.Score = view.Result?.Total ?? view.Score.Total;
    }

    /// <summary>Ends the play in progress, if any; each play yields its line once.</summary>
    public string? Close()
    {
        if (_play is not { } p)
        {
            return null;
        }

        _play = null;
        return JsonSerializer.Serialize(new
        {
            schema = Schema,
            time = p.Time.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture),
            score = Math.Max(0, p.Score),             // as the screen and the board show it
            roundsWon = p.RoundWins.Count(won => won),
            roundWins = p.RoundWins,                  // one entry per round that ended
            mode = p.Keyboard ? "keyboard" : "voice",
            durationSec = Math.Round(p.Now - p.StartedAt, 1, MidpointRounding.AwayFromZero),
            heard = p.Heard,
            recognised = p.Recognised,
            recognisedPct = p.Heard == 0
                ? (int?)null
                : (int)Math.Round(100.0 * p.Recognised / p.Heard, MidpointRounding.AwayFromZero),
            avgReactionMs = p.Reactions == 0
                ? (int?)null
                : (int)Math.Round(1000 * p.ReactionSum / p.Reactions, MidpointRounding.AwayFromZero),
            onsetAssumed = AssumedOnsets() - p.AssumedBefore,
            finished = p.Finished,
            abandonedIn = p.Finished ? null : p.Phase.ToString(),
        });
    }

    private sealed class Play
    {
        public DateTimeOffset Time;
        public double StartedAt;
        public double Now;
        public Phase Phase;
        public bool Keyboard;
        public bool Finished;
        public int Score;
        public readonly List<bool> RoundWins = new();
        public int Heard;
        public int AssumedBefore;
        public int Recognised;
        public int Reactions;
        public double ReactionSum;
    }
}

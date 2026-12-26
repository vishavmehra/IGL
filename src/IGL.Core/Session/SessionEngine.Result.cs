using System;
using System.Globalization;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Rules;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    private void ShowResult(TickEvents events)
    {
        SessionState s = _state;
        DateOnly today = _day.Today;
        LeaderboardModel.Rollover(_board, today, _cfg);

        int total = Math.Max(0, s.Score.Total);       // the screen and the board never show a negative score
        int? fastest = s.Score.FastestReaction == double.MaxValue
            ? null
            : (int)Math.Round(s.Score.FastestReaction * 1000, MidpointRounding.AwayFromZero);
        int accuracy = s.Score.CallsTotal == 0
            ? 0
            : (int)Math.Round(100.0 * s.Score.CallsCorrect / s.Score.CallsTotal, MidpointRounding.AwayFromZero);
        CallRecord? best = ScoreModel.BestCall(s.Calls);
        string title = Titles.TextFor(total, _cfg);

        // Percentile is asked before this play is recorded, so the player is not compared with themselves.
        int? faster = !KeyboardPlay && fastest is int ms ? LeaderboardModel.Percentile(_board, ms, today) : null;
        s.Result = new ResultSummary(total, title, s.Score.RoundsWon, fastest, accuracy, faster, best, null);

        events.All.Add(new SessionResult(s.Now, s.Score.Copy(), title, best));
        Say(VoiceEvent.SessionEnd, events.All);
    }

    // Staff can leave keyboard mode before the save, so the mode now does not say how it was scored.
    private bool KeyboardPlay => _state.KeyboardMode || _state.KeyboardCallAccepted;

    /// <summary>The one place a session reaches disk.</summary>
    private void CommitScore(string raw, TickEvents events)
    {
        SessionState s = _state;
        ResultSummary result = s.Result!;
        DateOnly today = _day.Today;
        LeaderboardModel.Rollover(_board, today, _cfg);

        string initials = InitialsFilter.Normalise(raw, _cfg);
        if (!InitialsFilter.IsAllowed(initials, _cfg))
        {
            initials = LeaderboardModel.NextDefaultTag(_board, _cfg);
        }

        var entry = new LeaderboardEntry
        {
            Initials = initials,
            Score = result.Total,
            Title = result.Title,
            FastestMs = result.FastestMs,
            Mode = KeyboardPlay ? LeaderboardEntry.KeyboardMode : LeaderboardEntry.VoiceMode,
            At = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        };
        int rank = LeaderboardModel.Add(_board, entry, today, _cfg);
        // Keys react faster than voices, so their times stay out of the pool voice players are ranked in.
        LeaderboardModel.RecordPlay(_board, KeyboardPlay ? null : result.FastestMs, today, _cfg);
        _store.Save(_board);

        s.Result = result with { Rank = rank };
        events.All.Add(new LeaderboardUpdated(s.Now, rank, result.Total));
        Enter(Phase.LeaderboardShow, events);
    }
}

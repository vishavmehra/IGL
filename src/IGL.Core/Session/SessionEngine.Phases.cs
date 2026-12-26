using System;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    /// <summary>How long the current phase may last; null only for Attract.</summary>
    private double? PhaseLength() => _state.Phase switch
    {
        Phase.Calibrate => _cfg.CalibrateTimeoutSeconds,
        Phase.Briefing => _cfg.PracticeCallSeconds + _cfg.PracticeOrderSeconds,   // RunPractice usually ends it sooner
        Phase.RoundIntro => _cfg.RoundIntroSeconds,
        Phase.RoundLive => Math.Min(_state.CurrentRound!.EndAt, _cfg.RoundMaxSeconds),
        Phase.RoundResolve => _cfg.RoundResolveSeconds,
        Phase.Result => _cfg.ResultSeconds,
        Phase.Replay => _state.ReplayLength ?? _cfg.ReplayMaxSeconds,
        Phase.Initials => _cfg.InitialsTimeoutSeconds,
        Phase.LeaderboardShow => _cfg.LeaderboardShowSeconds,
        Phase.Reset => _cfg.ResetSeconds,
        _ => null,
    };

    private void Enter(Phase to, TickEvents events)
    {
        SessionState s = _state;
        Phase from = s.Phase;
        s.Phase = to;
        s.TimeInPhase = 0;
        s.ActiveHints.Clear();
        events.All.Add(new PhaseChanged(s.Now, from, to));

        switch (to)
        {
            case Phase.Briefing:
                StartPractice();
                break;
            case Phase.RoundIntro:
                StartRound(events);
                break;
            case Phase.RoundLive:
                s.RoundStartedAt = s.Now;
                break;
            case Phase.Result:
                ShowResult(events);
                break;
        }
    }

    // RoundLive is not here: it ends in RunRoundEnd, after this tick's calls and the fight.
    private void RunPhaseTimer(TickEvents events)
    {
        if (_state.Phase == Phase.RoundLive || PhaseLength() is not double length || _state.TimeInPhase < length)
        {
            return;
        }

        switch (_state.Phase)
        {
            case Phase.Calibrate:
                Enter(Phase.Briefing, events);
                break;
            case Phase.RoundIntro:
                Enter(Phase.RoundLive, events);
                break;
            case Phase.RoundResolve:
                Enter(_state.RoundIndex + 1 < _cfg.RoundCount ? Phase.RoundIntro : Phase.Result, events);
                break;
            case Phase.Result:
                Enter(Phase.Replay, events);
                break;
            case Phase.Replay:
                Enter(Phase.Initials, events);
                break;
            case Phase.Initials:
                CommitScore("", events);
                break;
            case Phase.LeaderboardShow:
                Enter(Phase.Reset, events);
                break;
        }
    }

    private void RunSessionEnd(TickEvents events)
    {
        SessionState s = _state;
        if (s.Phase is Phase.Attract or Phase.Reset)
        {
            return;
        }

        bool walkedAway = s.Phase is Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve
                          && s.Now - s.LastInputTime >= _cfg.WalkAwaySeconds;
        if (walkedAway || s.Now - s.SessionStartedAt >= _cfg.MaxSessionSeconds)
        {
            Enter(Phase.Reset, events);
        }
    }
}

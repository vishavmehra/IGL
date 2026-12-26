using System;
using IGL.Core.Leaderboard;
using IGL.Core.Voice;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    private void Handle(InputEvent input, TickEvents events)
    {
        SessionState s = _state;
        switch (input)
        {
            case ButtonPressed:
                OnButtonPressed(events);
                break;
            case ButtonReleased:
                s.ButtonHeld = false;
                s.LastInputTime = s.Now;
                break;
            case SpeechOnset onset:
                OnSpeechOnset(onset);
                break;
            case SpeechFinal final:
                s.PendingOnset = null;
                s.LastInputTime = s.Now;
                if (CanSpeak(final.OnsetAt))
                {
                    Speak(CallParser.Parse(final.Text, final.Conf, _cfg), final.OnsetAt, events);
                }
                else if (s.Phase == Phase.Briefing)
                {
                    Practise(CallParser.Parse(final.Text, final.Conf, _cfg), events);
                }
                else if (s.Phase is Phase.RoundIntro or Phase.RoundResolve)
                {
                    // Too early or too late to count, but the player spoke: show what was heard, or "Say again?".
                    events.Heard.Add(new UtteranceHeard(s.Now, CallParser.Parse(final.Text, final.Conf, _cfg)));
                }

                break;
            case KeyboardCall key:
                s.LastInputTime = s.Now;

                // Outside keyboard mode a key press would put keyboard scores on the voice board.
                bool live = CanSpeak(key.At);
                if (s.KeyboardMode && (live || s.Phase == Phase.Briefing))
                {
                    bool empty = key.Zone is null && key.Order is null;
                    var typed = new ParsedUtterance(empty ? null : key.Count, key.Zone, key.Order, "", 1f, empty);
                    if (live)
                    {
                        s.KeyboardCallAccepted = true;
                        Speak(typed, key.At, events);
                    }
                    else
                    {
                        Practise(typed, events);
                    }
                }

                break;
            case InitialsSubmitted initials:
                s.LastInputTime = s.Now;
                if (s.Phase == Phase.Initials)
                {
                    CommitScore(initials.Initials, events);
                }

                break;
            case CalibrationDone done:
                if (s.Phase == Phase.Calibrate)
                {
                    s.NoiseFloorDb = done.NoiseFloorDb;
                    Enter(Phase.Briefing, events);
                }

                break;
            case ReplayFinished:
                if (s.Phase == Phase.Replay)
                {
                    s.ReplayLength ??= Math.Clamp(
                        s.TimeInPhase + _cfg.ReplayTailSeconds, _cfg.ReplayMinSeconds, _cfg.ReplayMaxSeconds);
                }

                break;
            case StaffCommand staff:
                OnStaff(staff.Cmd);
                break;
        }
    }

    private void OnButtonPressed(TickEvents events)
    {
        SessionState s = _state;
        s.ButtonHeld = true;
        s.LastInputTime = s.Now;
        s.ActiveHints.Remove(Config.Strings.HintHoldButton);

        switch (s.Phase)
        {
            case Phase.Attract:
                s.SessionStartedAt = s.Now;
                Enter(Phase.Calibrate, events);
                break;
            case Phase.Calibrate when !s.CalibrationRestarted:
                s.CalibrationRestarted = true;
                s.TimeInPhase = 0;
                break;
            case Phase.Result when s.TimeInPhase >= _cfg.ResultMinSeconds:
                Enter(Phase.Replay, events);
                break;
        }
    }

    private void OnSpeechOnset(SpeechOnset onset)
    {
        SessionState s = _state;
        if (s.ButtonHeld)
        {
            s.PendingOnset = onset.At;
            s.LastInputTime = s.Now;
        }
        else if (s.Phase is Phase.RoundIntro or Phase.RoundLive)
        {
            // Open-mic noise must not count as activity, or a loud hall would block walk-away.
            s.OpenMicOnsets.RemoveAll(t => onset.At - t > _cfg.HintHoldButtonWindow);
            s.OpenMicOnsets.Add(onset.At);
        }
    }

    private void OnStaff(StaffCommandId cmd)
    {
        // Staff act on the board the display shows, which after midnight is already the new day's.
        if (cmd is StaffCommandId.ClearBoard or StaffCommandId.RemoveLastEntry)
        {
            LeaderboardModel.Rollover(_board, _day.Today, _cfg);
        }

        switch (cmd)
        {
            case StaffCommandId.ClearBoard:
                LeaderboardModel.ClearToday(_board);
                _store.Save(_board);
                break;
            case StaffCommandId.RemoveLastEntry:
                if (LeaderboardModel.RemoveLast(_board))
                {
                    _store.Save(_board);
                }

                break;
            case StaffCommandId.ToggleKeyboardMode:
                _state.KeyboardMode = !_state.KeyboardMode;
                break;
        }
    }
}

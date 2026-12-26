using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    private bool CanSpeak(double onset) =>
        _state.Phase == Phase.RoundLive && !_state.FightDone && onset >= _state.PracticeEndedAt
        && !SpamGuard.IsLockedOut(_state.Spam, onset);

    /// <summary>One utterance, voice or keyboard. onset is when the player started.</summary>
    private void Speak(ParsedUtterance u, double onset, TickEvents events)
    {
        SessionState s = _state;
        onset = Math.Min(onset, s.Now);
        Hear(u, events);
        if (u.Unrecognised)
        {
            s.LastVerdict = null;
            return;
        }

        if (u.Zone is not null)
        {
            Call(u, onset, events);
        }

        if (u.Order is OrderId order)
        {
            Order(order, onset, events);
        }
    }

    /// <summary>Shows what was heard; an unrecognised phrase also gets "Say again?", not too often.</summary>
    private void Hear(ParsedUtterance u, TickEvents events)
    {
        SessionState s = _state;
        s.LastUtterance = u;
        events.Heard.Add(new UtteranceHeard(s.Now, u));
        if (u.Unrecognised && (s.LastSayAgainAt is not double last || s.Now - last >= _cfg.SayAgainCooldown))
        {
            s.LastSayAgainAt = s.Now;
            Say(VoiceEvent.SayAgain, events.Lines);
        }
    }

    private void Call(ParsedUtterance u, double onset, TickEvents events)
    {
        SessionState s = _state;
        CallRecord record = ScoreModel.ScoreCall(u, onset, s.Reveals, _arena, _cfg);
        if (record.Verdict != CallVerdict.NoTarget)
        {
            int index = s.Reveals.FindIndex(r => r.Id == record.RevealId);
            if (index >= 0)
            {
                s.Reveals[index] = s.Reveals[index] with { Called = true };
            }
        }

        s.LastDelta = ScoreModel.ApplyCall(s.Score, record, _cfg);
        s.LastVerdict = record.Verdict;
        s.Calls.Add(record);
        s.Director = Director.Update(s.Director, record, _cfg);
        s.CountEverSpoken |= u.Count is not null;
        if (record.Verdict == CallVerdict.Correct)
        {
            s.CorrectCallsThisRound++;
        }

        events.Scored.Add(new CallScored(s.Now, record));
        Say(record.Verdict switch
        {
            CallVerdict.Correct when record.CountSaid == 2 => VoiceEvent.CallCount2,
            CallVerdict.Correct when record.CountSaid == 3 => VoiceEvent.CallCount3,
            CallVerdict.Correct => VoiceEvent.CallCorrect,
            CallVerdict.Adjacent => VoiceEvent.CallAdjacent,
            CallVerdict.FriendlyFire => VoiceEvent.FriendlyFire,
            _ => VoiceEvent.CallWrong,
        }, events.Lines);

        if (record.Verdict == CallVerdict.NoTarget && SpamGuard.RegisterNoTarget(s.Spam, onset, _cfg))
        {
            ShowHint(Strings.UiSpam, events.Lines);
        }
    }

    private void Order(OrderId order, double onset, TickEvents events)
    {
        SessionState s = _state;
        double hitAt = HitAt;

        // Bots are planned from where they stand now, so an older input stamp would make them skip
        // forward. The same time is scored, which keeps "on time" and "arrived by the hit" in step.
        double at = s.Squad.Time;

        s.OrderEverGiven = true;
        s.ActiveHints.Remove(Strings.HintGiveOrder);

        // A repeat keeps the first time and the running paths: replanning would push arrivals back.
        bool changed = s.RoundOrder != order;
        if (changed)
        {
            s.RoundOrder = order;
            s.RoundOrderAt = at;
        }

        bool onTime = s.RoundOrderAt <= hitAt - _cfg.RotationSeconds;
        VoiceEvent spoken = order switch
        {
            OrderId.ROTATE_A => onTime ? VoiceEvent.RotateA : VoiceEvent.LateOrder,
            OrderId.ROTATE_B => onTime ? VoiceEvent.RotateB : VoiceEvent.LateOrder,
            OrderId.HOLD => VoiceEvent.Hold,
            OrderId.PUSH_MID => VoiceEvent.PushMid,
            _ => VoiceEvent.FallBack,
        };

        if (!s.ReadFakeAwarded && ScoreModel.IsReadFake(order, onset, s.Reveals, _cfg))
        {
            s.ReadFakeAwarded = true;
            s.LastDelta = ScoreModel.ApplyReadFake(s.Score, _cfg);
            spoken = VoiceEvent.ReadFake;
        }

        if (!s.PushMidAwarded && ScoreModel.IsPushMid(order, onset, s.Reveals, _cfg))
        {
            s.PushMidAwarded = true;
            s.LastDelta = ScoreModel.ApplyPushMid(s.Score, _cfg);
        }

        VoiceLine line = Say(spoken, events.Lines);
        events.Orders.Add(new OrderAccepted(s.Now, order, onTime, line.Speaker));
        if (changed)
        {
            IReadOnlyList<BotPlan> plans = Squad.Orders.Plan(order, s.Squad, at, _arena, _cfg);
            SquadMovement.Apply(s.Squad, plans);
            events.Plans.Add(new SquadPlanChanged(s.Now, plans.Select(p => p with { Path = p.Path.ToArray() }).ToArray()));
        }
    }

    /// <summary>Rotates through the lines of an event so the squad does not repeat itself.</summary>
    private VoiceLine Say(VoiceEvent voice, List<GameEvent> into)
    {
        VoiceLine[] lines = VoiceLines.All.Where(l => l.Event == voice).ToArray();
        VoiceLine line = lines[_state.VoiceLineCursor++ % lines.Length];
        into.Add(new VoiceLineRequested(_state.Now, line.Id, line.Speaker));
        return line;
    }

    private void ShowHint(string id, List<GameEvent> into)
    {
        if (!_state.ActiveHints.Contains(id))
        {
            _state.ActiveHints.Add(id);
        }

        into.Add(new HintRequested(_state.Now, id));
    }
}

using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

/// <summary>
/// The practice call. Nothing here scores, records, teaches the Director or draws from the round generator.
/// </summary>
public sealed partial class SessionEngine
{
    private const ZoneId PracticeZone = ZoneId.A_LONG;
    private const OrderId PracticeOrder = OrderId.ROTATE_A;

    private double StepSeconds =>
        _state.PracticeStep == PracticeStep.Call ? _cfg.PracticeCallSeconds : _cfg.PracticeOrderSeconds;

    private void StartPractice()
    {
        _state.Squad = SquadMovement.Default(_arena);
        _state.Squad.Time = _state.Now;
    }

    private void Practise(ParsedUtterance u, TickEvents events)
    {
        SessionState s = _state;
        Hear(u, events);

        if (s.PracticeStep == PracticeStep.Call && !s.PracticeCompleted && u.Zone == PracticeZone)
        {
            CompleteStep(events.Scored);
            Say(VoiceEvent.CallCorrect, events.Lines);
        }

        // A fast player gives the order during the beat after the call, or in the same breath.
        bool waiting = s.PracticeStep == PracticeStep.Order ? !s.PracticeCompleted : s.PracticeCompleted;
        if (waiting && u.Order == PracticeOrder)
        {
            if (s.PracticeStep == PracticeStep.Call)
            {
                NextStep();
            }

            CompleteStep(events.Scored);
            VoiceLine line = Say(VoiceEvent.RotateA, events.Lines);
            events.Orders.Add(new OrderAccepted(s.Now, PracticeOrder, true, line.Speaker));
            BotPlan[] plans = Squad.Orders.Plan(PracticeOrder, s.Squad, s.Squad.Time, _arena, _cfg).ToArray();
            SquadMovement.Apply(s.Squad, plans);
            events.Plans.Add(new SquadPlanChanged(s.Now, plans));
        }
    }

    private void CompleteStep(System.Collections.Generic.List<GameEvent> into)
    {
        _state.PracticeCompleted = true;
        _state.PracticeDoneAt = _state.TimeInPhase;
        into.Add(new PracticeStepDone(_state.Now, _state.PracticeStep, true));
    }

    private void NextStep()
    {
        _state.PracticeStep++;
        _state.PracticeCompleted = false;
        _state.PracticeStepStartedAt = _state.TimeInPhase;
    }

    // The beat never outlasts its step, so Briefing is at most the two steps long (SessionLength contract).
    private void RunPractice(TickEvents events)
    {
        SessionState s = _state;
        if (s.Phase != Phase.Briefing)
        {
            return;
        }

        bool timedOut = s.TimeInPhase - s.PracticeStepStartedAt >= StepSeconds;
        bool beatOver = s.PracticeCompleted && s.TimeInPhase - s.PracticeDoneAt >= _cfg.PracticeBeatSeconds;
        if (!timedOut && !beatOver)
        {
            return;
        }

        if (!s.PracticeCompleted)
        {
            events.All.Add(new PracticeStepDone(s.Now, s.PracticeStep, false));
        }

        NextStep();
        if (s.PracticeStep == PracticeStep.Done)
        {
            // Round 1 starts as if nobody had practised.
            s.PracticeEndedAt = s.Now;
            s.LastSayAgainAt = null;
            s.VoiceLineCursor = 0;
            Enter(Phase.RoundIntro, events);
        }
    }
}

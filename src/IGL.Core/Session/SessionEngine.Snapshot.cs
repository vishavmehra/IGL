using System;
using System.Linq;
using IGL.Core.Squad;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    /// <summary>Copies only: nothing returned here can reach live state.</summary>
    public SessionView Snapshot()
    {
        SessionState s = _state;
        bool live = s.Phase == Phase.RoundLive;
        double? left = PhaseLength() is double length ? Math.Max(0, length - s.TimeInPhase) : null;

        RevealView[] reveals = live
            ? s.Reveals.Where(r => r.ShownAt <= s.Now && s.Now < r.HiddenAt)
                .Select(r => new RevealView(r.Id, r.Source.Zone, r.Source.Count, r.Source.Friendly, r.HiddenAt - s.Now))
                .ToArray()
            : Array.Empty<RevealView>();

        bool practising = s.Phase == Phase.Briefing;
        double? stepLeft = practising
            ? Math.Max(0, _cfg.PracticeStepSeconds - (s.TimeInPhase - s.PracticeStepStartedAt))
            : null;
        if (practising && s.PracticeStep == PracticeStep.Call && !s.PracticeCompleted)
        {
            reveals = new[] { new RevealView(-1, PracticeZone, 1, false, stepLeft!.Value) };
        }

        BotView[] bots = s.Squad.Bots
            .Select(b => new BotView(b.Id, b.Position, b.Destination, b.Order, BehaviourTree.Evaluate(
                b, s.Squad.Time,
                s.FightDone && b.Destination == s.CurrentRound!.HitSite && s.Squad.Time >= b.ArriveAt)))
            .ToArray();

        return new SessionView(
            s.Now, s.Phase, left, s.RoundIndex, s.KeyboardMode,
            live && !s.FightDone ? Math.Max(0, HitAt - s.Now) : null,
            reveals, bots, s.Score.Copy(), s.LastDelta, s.LastUtterance, s.LastVerdict,
            s.ActiveHints.ToArray(), s.Result)
        {
            PracticeStep = s.PracticeStep,
            PracticeTimeLeft = stepLeft,
            PracticeCompleted = practising && s.PracticeCompleted,
            HintZone = s.ActiveHints.Contains(Config.Strings.HintSayZone) ? s.HintZone : null,
            HintSite = s.ActiveHints.Contains(Config.Strings.HintGiveOrder) ? s.CurrentRound!.HitSite : null,
        };
    }
}

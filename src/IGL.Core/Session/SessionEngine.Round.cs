using System;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    /// <summary>Absolute session time of the hit; script times count from RoundLive.</summary>
    private double HitAt => _state.RoundStartedAt + Math.Min(_state.CurrentRound!.HitAt, _cfg.RoundMaxSeconds);

    private void StartRound(TickEvents events)
    {
        SessionState s = _state;
        s.RoundIndex = s.CurrentRound is null ? 0 : s.RoundIndex + 1;

        DirectorParams levers = Director.Params(s.Director, s.RoundIndex, _cfg);
        s.CurrentRound = RoundGenerator.Generate(
            s.RoundIndex, levers, s.Rng.Fork((ulong)s.RoundIndex + 1), _arena, s.SiteHistory.ToArray(), _cfg);
        s.SiteHistory.Add(s.CurrentRound.HitSite);

        s.NextRevealIndex = 0;
        s.Reveals.Clear();
        s.HiddenRevealIds.Clear();
        s.OpenMicOnsets.Clear();
        s.RoundOrder = null;
        s.RoundOrderAt = 0;
        s.ReadFakeAwarded = false;
        s.PushMidAwarded = false;
        s.FightDone = false;
        s.CorrectCallsThisRound = 0;
        s.RoundStartTotal = s.Score.Total;
        s.LastDelta = 0;
        s.LastUtterance = null;
        s.LastVerdict = null;

        s.Squad = SquadMovement.Default(_arena);
        s.Squad.Time = s.Now;

        if (s.RoundIndex == 1 && !s.CountEverSpoken)
        {
            HintOnce(Strings.HintCounts, events);
        }
        else if (s.RoundIndex == 2)
        {
            HintOnce(Strings.HintFake, events);
        }
    }

    private void RunReveals(TickEvents events)
    {
        SessionState s = _state;
        if (s.Phase != Phase.RoundLive)
        {
            return;
        }

        var script = s.CurrentRound!.Reveals;
        while (s.NextRevealIndex < script.Count && s.RoundStartedAt + script[s.NextRevealIndex].At <= s.Now)
        {
            RevealEvent source = script[s.NextRevealIndex++];
            var reveal = new RevealInstance(source, s.NextRevealId++, s.RoundStartedAt + source.At, false);
            s.Reveals.Add(reveal);
            events.All.Add(new RevealShown(s.Now, reveal));

            // The session's finale: the last reveal of the last round. Each round runs once, so it is raised once.
            if (s.RoundIndex == _cfg.RoundCount - 1 && s.NextRevealIndex == script.Count)
            {
                events.All.Add(new LastCallShown(s.Now));
            }
        }

        foreach (RevealInstance reveal in s.Reveals)
        {
            if (reveal.HiddenAt <= s.Now && s.HiddenRevealIds.Add(reveal.Id))
            {
                events.All.Add(new RevealHidden(s.Now, reveal.Id));
            }
        }
    }

    private void RunSquad()
    {
        SquadState squad = _state.Squad;
        if (squad.Bots.Count > 0)
        {
            SquadMovement.Advance(squad, _state.Now - squad.Time);
        }
    }

    private void RunFight(TickEvents events)
    {
        SessionState s = _state;
        if (s.Phase != Phase.RoundLive || s.FightDone || s.Now < HitAt)
        {
            return;
        }

        s.FightDone = true;
        RoundScript round = s.CurrentRound!;
        double hitAt = HitAt;
        ZoneId site = round.HitSite;

        // Order points are settled here, once, so shouting orders cannot farm them.
        OrderScore order = ScoreModel.ScoreOrder(s.RoundOrder, s.RoundOrderAt, site, hitAt, _cfg);
        ScoreModel.ApplyOrder(s.Score, order);

        var input = new FightInput(
            site, hitAt, FightModel.CountAttackers(round, _arena, _cfg), SquadMovement.ArrivalTimes(s.Squad, site),
            order.CorrectSite ? s.RoundOrderAt : null, s.CorrectCallsThisRound, s.RoundIndex,
            s.Director.SkillEstimate, s.MercyRerollsLeft,
            s.RoundOrder == OrderId.FALL_BACK ? s.Squad.Bots.Count : 0);
        FightOutcome outcome = FightModel.Resolve(input, s.Rng, _cfg);
        if (outcome.MercyUsed)
        {
            s.MercyRerollsLeft--;
        }

        s.Director = Director.RecordOrder(s.Director, order.CorrectSite && order.OnTime, _cfg);
        int winPoints = outcome.DefendersWon ? ScoreModel.ApplyRoundWin(s.Score, _cfg) : 0;
        s.LastDelta = order.Points + winPoints;
        // Before the result: squad events come ahead of fight events within a tick.
        if (input.Retakers > 0)
        {
            Retake(site, events);
        }

        events.All.Add(new FightResolved(s.Now, site, outcome.DefendersWon, outcome.PWin, input.Attackers));

        double spare = hitAt - _cfg.RotationSeconds - s.RoundOrderAt;
        bool clutch = order.CorrectSite && spare >= 0 && spare < _cfg.ClutchMarginSeconds;
        Say(!outcome.DefendersWon ? VoiceEvent.RoundLost : clutch ? VoiceEvent.Clutch : VoiceEvent.RoundWon,
            events.All);
        events.All.Add(new RoundEnded(s.Now, s.RoundIndex, outcome.DefendersWon, s.Score.Total - s.RoundStartTotal));
    }

    /// <summary>Only movement: the fight is already decided, this shows the squad coming back.</summary>
    private void Retake(ZoneId site, TickEvents events)
    {
        SessionState s = _state;
        OrderId rotate = site == ZoneId.A_SITE ? OrderId.ROTATE_A : OrderId.ROTATE_B;
        BotPlan[] plans = Squad.Orders.Plan(rotate, s.Squad, s.Squad.Time, _arena, _cfg)
            .Select(p => p with { Order = OrderId.FALL_BACK }).ToArray();
        SquadMovement.Apply(s.Squad, plans);
        events.All.Add(new SquadPlanChanged(s.Now, plans));   // speech buckets are already flushed here
    }

    private void RunRoundEnd(TickEvents events)
    {
        SessionState s = _state;
        if (s.Phase == Phase.RoundLive && s.FightDone && s.Now >= s.RoundStartedAt + PhaseLength()!.Value)
        {
            Enter(Phase.RoundResolve, events);
        }
    }
}

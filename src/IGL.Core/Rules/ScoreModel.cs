using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Voice;

namespace IGL.Core.Rules;

public static class ScoreModel
{
    public static CallRecord ScoreCall(ParsedUtterance u, double onset, IReadOnlyList<RevealInstance> reveals,
                                       ArenaGraph arena, Balance cfg)
    {
        ZoneId said = u.Zone!.Value;
        RevealInstance? match = Match(said, onset, reveals, arena, cfg);
        if (match is null)
            return new CallRecord(CallRecord.NoReveal, onset, 0, said, u.Count, CallVerdict.NoTarget, 0);

        CallVerdict verdict =
            match.Source.Friendly ? CallVerdict.FriendlyFire
            : match.Source.Zone == said ? CallVerdict.Correct
            : arena.AreAdjacent(said, match.Source.Zone) ? CallVerdict.Adjacent
            : CallVerdict.Wrong;
        double reaction = Timing.Reaction(onset, match.ShownAt, cfg);
        return new CallRecord(match.Id, onset, reaction, said, u.Count, verdict,
                              Points(verdict, u.Count, match.Source.Count, reaction, cfg));
    }

    public static int ApplyCall(ScoreSheet sheet, CallRecord record, Balance cfg)
    {
        if (record.Verdict == CallVerdict.NoTarget)
            return 0;

        sheet.CallsTotal++;
        int bonus = 0;
        if (record.Verdict == CallVerdict.Correct)
        {
            sheet.CallsCorrect++;
            sheet.Streak++;
            bonus = Math.Min(cfg.StreakStep * (sheet.Streak - 1), cfg.StreakCap);
        }
        else
        {
            sheet.Streak = 0;
        }

        if (record.Verdict is CallVerdict.Correct or CallVerdict.Adjacent)
            sheet.FastestReaction = Math.Min(sheet.FastestReaction, record.ReactionSec);

        int added = record.Points + bonus;
        sheet.CallPoints += added;
        sheet.Total += added;
        return added;
    }

    public static OrderScore ScoreOrder(OrderId? order, double orderAt, ZoneId hitSite, double hitAt, Balance cfg)
    {
        if (order is not (OrderId.ROTATE_A or OrderId.ROTATE_B))
            return new OrderScore(false, false, 0);

        ZoneId target = order == OrderId.ROTATE_A ? ZoneId.A_SITE : ZoneId.B_SITE;
        if (target != hitSite)
            return new OrderScore(false, false, cfg.PtsOrderWrong);

        bool onTime = orderAt <= hitAt - cfg.RotationSeconds;
        return new OrderScore(true, onTime, onTime ? cfg.PtsOrderOnTime : cfg.PtsOrderLate);
    }

    public static void ApplyOrder(ScoreSheet sheet, OrderScore score)
    {
        sheet.OrderPoints += score.Points;
        sheet.Total += score.Points;
    }

    public static bool IsReadFake(OrderId order, double at, IReadOnlyList<RevealInstance> reveals, Balance cfg) =>
        order == OrderId.HOLD && Answers(reveals, at, cfg.ReadFakeGrace, r => r.Friendly);

    public static bool IsPushMid(OrderId order, double at, IReadOnlyList<RevealInstance> reveals, Balance cfg) =>
        order == OrderId.PUSH_MID && Answers(reveals, at, cfg.PushMidGrace, IsMidEnemy);

    public static int ApplyReadFake(ScoreSheet sheet, Balance cfg) => ApplyBonus(sheet, cfg.PtsReadFake);

    public static int ApplyPushMid(ScoreSheet sheet, Balance cfg) => ApplyBonus(sheet, cfg.PtsPushMid);

    public static int ApplyRoundWin(ScoreSheet sheet, Balance cfg)
    {
        sheet.RoundPoints += cfg.PtsRoundWin;
        sheet.Total += cfg.PtsRoundWin;
        sheet.RoundsWon++;
        return cfg.PtsRoundWin;
    }

    public static CallRecord? BestCall(IReadOnlyList<CallRecord> calls)
    {
        CallRecord? best = null;
        foreach (CallRecord call in calls)
        {
            if (call.Verdict is not (CallVerdict.Correct or CallVerdict.Adjacent))
                continue;

            if (best is null || call.Points > best.Points
                || (call.Points == best.Points && call.ReactionSec < best.ReactionSec))
                best = call;
        }

        return best;
    }

    public static int TheoreticalMax(IReadOnlyList<RoundScript> scripts, Balance cfg)
    {
        // Runs the real Apply methods so the bound cannot drift from the streak and bonus rules.
        var sheet = new ScoreSheet();
        var perfect = new CallRecord(0, 0, cfg.SpeedFloor, null, null, CallVerdict.Correct,
                                     cfg.PtsZoneCorrect + cfg.PtsCountCorrect + cfg.SpeedBonusMax);
        foreach (RoundScript script in scripts)
        {
            bool hasFake = false;
            foreach (RevealEvent reveal in script.Reveals)
            {
                if (reveal.Friendly)
                    hasFake = true;
                else
                    ApplyCall(sheet, perfect, cfg);
            }

            ApplyOrder(sheet, new OrderScore(true, true, cfg.PtsOrderOnTime));
            ApplyRoundWin(sheet, cfg);
            if (script.Reveals.Any(IsMidEnemy))
                ApplyPushMid(sheet, cfg);
            if (hasFake)
                ApplyReadFake(sheet, cfg);
        }

        return sheet.Total;
    }

    private static bool IsMidEnemy(RevealEvent reveal) => !reveal.Friendly && reveal.Zone == ZoneId.MID;

    /// <summary>Was it said while such a reveal showed, or just after? Judged by when the player started.</summary>
    private static bool Answers(IReadOnlyList<RevealInstance> reveals, double at, double grace,
                                Func<RevealEvent, bool> wanted) =>
        reveals.Any(r => wanted(r.Source) && r.ShownAt <= at && at <= r.HiddenAt + grace);

    /// <summary>Extra points for an order that reads the moment; it never stands in for the rotation.</summary>
    private static int ApplyBonus(ScoreSheet sheet, int points)
    {
        sheet.OrderPoints += points;
        sheet.Total += points;
        return points;
    }

    private static RevealInstance? Match(ZoneId said, double onset, IReadOnlyList<RevealInstance> reveals,
                                         ArenaGraph arena, Balance cfg)
    {
        RevealInstance? best = null;
        int bestRank = 0;
        foreach (RevealInstance reveal in reveals)
        {
            if (reveal.Called || !Timing.IsCallable(onset, reveal.ShownAt, reveal.Source.Window, cfg))
                continue;

            int rank = reveal.Source.Zone == said ? 3 : arena.AreAdjacent(said, reveal.Source.Zone) ? 2 : 1;
            // A far-off call must not be punished as shooting a teammate the player never mentioned.
            if (rank == 1 && reveal.Source.Friendly)
                continue;

            if (best is null || rank > bestRank || (rank == bestRank && reveal.ShownAt > best.ShownAt))
            {
                best = reveal;
                bestRank = rank;
            }
        }

        return best;
    }

    private static int Points(CallVerdict verdict, int? countSaid, int actual, double reaction, Balance cfg)
    {
        if (verdict == CallVerdict.FriendlyFire)
            return cfg.PtsFriendlyFire;

        int count = countSaid is null ? 0 : countSaid == actual ? cfg.PtsCountCorrect : cfg.PtsCountWrong;
        return verdict switch
        {
            CallVerdict.Correct => cfg.PtsZoneCorrect + count + Timing.SpeedBonus(reaction, cfg),
            CallVerdict.Adjacent => cfg.PtsZoneAdjacent + count + Timing.SpeedBonus(reaction, cfg),
            _ => cfg.PtsZoneWrong + count,
        };
    }
}

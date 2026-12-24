using System;
using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Voice;

namespace IGL.Core.Rules;

public static class ScoreModel
{
    public static CallRecord ScoreCall(ParsedUtterance u, double onset, IReadOnlyList<RevealInstance> reveals,
                                       ArenaGraph arena, Balance cfg) => throw new NotImplementedException();

    public static int ApplyCall(ScoreSheet sheet, CallRecord record, Balance cfg) =>
        throw new NotImplementedException();

    public static OrderScore ScoreOrder(OrderId? order, double orderAt, ZoneId hitSite, double hitAt, Balance cfg) =>
        throw new NotImplementedException();

    public static void ApplyOrder(ScoreSheet sheet, OrderScore score) => throw new NotImplementedException();

    public static bool IsReadFake(OrderId order, double at, IReadOnlyList<RevealInstance> reveals, Balance cfg) =>
        throw new NotImplementedException();

    public static int ApplyReadFake(ScoreSheet sheet, Balance cfg) => throw new NotImplementedException();

    public static int ApplyRoundWin(ScoreSheet sheet, Balance cfg) => throw new NotImplementedException();

    public static CallRecord? BestCall(IReadOnlyList<CallRecord> calls) => throw new NotImplementedException();

    public static int TheoreticalMax(IReadOnlyList<RoundScript> scripts, Balance cfg) =>
        throw new NotImplementedException();
}

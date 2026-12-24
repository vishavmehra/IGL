using System;
using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Core.Rounds;

public static class Director
{
    public static DirectorState Update(DirectorState s, CallRecord c, Balance cfg) =>
        throw new NotImplementedException();

    public static DirectorState RecordOrder(DirectorState s, bool correctOnTime, Balance cfg) =>
        throw new NotImplementedException();

    public static DirectorParams Params(DirectorState s, int roundIndex, Balance cfg) =>
        throw new NotImplementedException();
}

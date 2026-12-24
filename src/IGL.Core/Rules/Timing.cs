using System;
using IGL.Core.Config;

namespace IGL.Core.Rules;

public static class Timing
{
    public static double Reaction(double onset, double shownAt, Balance cfg) => throw new NotImplementedException();

    public static bool IsCallable(double onset, double shownAt, double window, Balance cfg) =>
        throw new NotImplementedException();

    public static int SpeedBonus(double reaction, Balance cfg) => throw new NotImplementedException();
}

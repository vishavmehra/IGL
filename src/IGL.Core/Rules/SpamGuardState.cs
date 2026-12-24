using System.Collections.Generic;

namespace IGL.Core.Rules;

public sealed class SpamGuardState
{
    public List<double> NoTargetTimes = new();
    public double LockedUntil;
}

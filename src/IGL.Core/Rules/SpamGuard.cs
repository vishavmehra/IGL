using System;
using IGL.Core.Config;

namespace IGL.Core.Rules;

public static class SpamGuard
{
    public static bool IsLockedOut(SpamGuardState state, double at) => throw new NotImplementedException();

    public static bool RegisterNoTarget(SpamGuardState state, double at, Balance cfg) =>
        throw new NotImplementedException();
}

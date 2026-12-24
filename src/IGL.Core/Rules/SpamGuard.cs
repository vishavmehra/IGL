using IGL.Core.Config;

namespace IGL.Core.Rules;

public static class SpamGuard
{
    public static bool IsLockedOut(SpamGuardState state, double at) => at < state.LockedUntil;

    public static bool RegisterNoTarget(SpamGuardState state, double at, Balance cfg)
    {
        state.NoTargetTimes.Add(at);
        state.NoTargetTimes.RemoveAll(t => at - t > cfg.SpamWindow);
        if (state.NoTargetTimes.Count <= cfg.SpamCount)
            return false;

        state.LockedUntil = at + cfg.SpamLockout;
        state.NoTargetTimes.Clear();
        return true;
    }
}

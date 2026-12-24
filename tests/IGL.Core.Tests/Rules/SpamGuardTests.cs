using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Core.Tests.Rules;

public class SpamGuardTests
{
    private static readonly Balance Cfg = new();

    [Fact]
    public void RegisterNoTarget_FifthInWindow_LocksForTwoSeconds()
    {
        var state = new SpamGuardState();
        for (int i = 0; i < 4; i++)
            Assert.False(SpamGuard.RegisterNoTarget(state, i, Cfg));

        Assert.True(SpamGuard.RegisterNoTarget(state, 5, Cfg));   // first entry exactly 5 s old still counts
        Assert.Empty(state.NoTargetTimes);
        Assert.True(SpamGuard.IsLockedOut(state, 5));
        Assert.True(SpamGuard.IsLockedOut(state, 6.999));
        Assert.False(SpamGuard.IsLockedOut(state, 7));
    }

    [Fact]
    public void RegisterNoTarget_OldEntries_AreDropped()
    {
        var state = new SpamGuardState();
        for (int i = 0; i < 4; i++)
            SpamGuard.RegisterNoTarget(state, i, Cfg);

        Assert.False(SpamGuard.RegisterNoTarget(state, 5.001, Cfg));
        Assert.Equal(4, state.NoTargetTimes.Count);
    }

    [Fact]
    public void IsLockedOut_FreshState_IsFalse() => Assert.False(SpamGuard.IsLockedOut(new SpamGuardState(), 0));
}

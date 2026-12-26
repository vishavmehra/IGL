using IGL.Core.Arena;
using IGL.Core.Rounds;
using IGL.Core.Session;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Session;

/// <summary>"Push mid" at an enemy seen in MID earns a small bonus and nothing else changes (G-19).</summary>
public sealed class PushMidTests
{
    [Fact]
    public void PushMid_WhileTheEnemyShows_AddsTheBonus()
    {
        var rig = Live();
        ShowInMid(rig);

        rig.Say("push mid");

        Assert.Equal(60, rig.View.Score.OrderPoints);
        Assert.Equal(60, rig.View.Score.Total);
        Assert.Equal(60, rig.View.LastDelta);
    }

    [Theory]
    [InlineData(1.9, 60)]
    [InlineData(2.1, 0)]
    public void PushMid_AfterTheEnemyHid_CountsOnlyWithinTheGrace(double late, int expected)
    {
        var rig = Live();
        double hidden = ShowInMid(rig).HiddenAt;
        rig.RunUntil(() => rig.Now >= hidden + 2.5);

        rig.Send(new SpeechFinal(rig.Now, hidden + late, "push mid", 0.9f));      // judged by onset

        Assert.Equal(expected, rig.View.Score.OrderPoints);
    }

    [Fact]
    public void PushMid_SpokenBeforeTheEnemyShowed_EarnsNothing()
    {
        var rig = Live();
        double shown = ShowInMid(rig).ShownAt;

        rig.Send(new SpeechFinal(rig.Now, shown - 0.1, "push mid", 0.9f));

        Assert.Equal(0, rig.View.Score.Total);
    }

    [Theory]
    [InlineData(ZoneId.MID, true)]          // a teammate
    [InlineData(ZoneId.GARDEN, false)]      // an enemy somewhere else
    public void PushMid_WithNoEnemyInMid_EarnsNothing(ZoneId zone, bool friendly)
    {
        var rig = Live();
        Show(rig, zone, friendly);

        rig.Say("push mid");

        Assert.Equal(0, rig.View.Score.Total);
    }

    [Fact]
    public void PushMid_WithNoReveal_EarnsNothing()
    {
        var rig = Live();

        rig.Say("push mid");

        Assert.Equal(0, rig.View.Score.Total);
    }

    [Theory]
    [InlineData("hold")]
    [InlineData("fall back")]
    public void OtherOrders_WithAnEnemyInMid_EarnNothing(string order)
    {
        var rig = Live();
        ShowInMid(rig);

        rig.Say(order);

        Assert.Equal(0, rig.View.Score.Total);
    }

    [Fact]
    public void PushMid_TwiceInARound_PaysOnce_AndAgainNextRound()
    {
        var rig = Live();
        ShowInMid(rig);
        rig.Say("push mid");
        rig.Say("push mid");
        Assert.Equal(60, rig.View.Score.OrderPoints);

        rig.RunUntil(Phase.RoundResolve);
        rig.RunUntil(Phase.RoundLive);
        int before = rig.View.Score.OrderPoints;
        ShowInMid(rig);
        rig.Say("push mid");

        Assert.Equal(before + 60, rig.View.Score.OrderPoints);
    }

    [Fact]
    public void PushMid_IsForgottenByAReset()
    {
        var rig = Live();
        ShowInMid(rig);
        rig.Say("push mid");

        rig.Staff(StaffCommandId.Reset);

        Assert.False(rig.State.PushMidAwarded);
        Assert.Equal(0, rig.View.Score.Total);
    }

    [Fact]
    public void PushMid_FromTheKeyboard_AddsTheBonus()
    {
        var rig = new Rig();
        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.DriveTo(Phase.RoundLive);
        ShowInMid(rig);

        rig.Send(new KeyboardCall(rig.Now, null, null, OrderId.PUSH_MID));

        Assert.Equal(60, rig.View.Score.OrderPoints);
    }

    [Theory]
    [InlineData(true, 260)]     // the rotation still scores in full
    [InlineData(false, 60)]     // and the push does not stand in for it
    public void PushMid_LeavesTheRotationAsItWas(bool rotate, int orderPoints)
    {
        var rig = Live();
        ShowInMid(rig);
        rig.Say("push mid");
        if (rotate)
        {
            rig.Say(rig.State.CurrentRound!.HitSite == ZoneId.A_SITE ? "rotate a" : "rotate b");
        }

        rig.RunUntil(() => rig.Log.OfType<FightResolved>().Any());

        Assert.Equal(orderPoints, rig.View.Score.OrderPoints);
    }

    private static Rig Live()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.RoundLive);
        return rig;
    }

    private static RevealInstance ShowInMid(Rig rig) => Show(rig, ZoneId.MID, friendly: false);

    /// <summary>Puts a reveal on the table now: the generator only sends a mid enemy in some round 2s.</summary>
    private static RevealInstance Show(Rig rig, ZoneId zone, bool friendly)
    {
        var reveal = new RevealInstance(new RevealEvent(0, zone, 1, friendly, 1.0), 100, rig.Now, false);
        rig.State.Reveals.Add(reveal);
        return reveal;
    }
}

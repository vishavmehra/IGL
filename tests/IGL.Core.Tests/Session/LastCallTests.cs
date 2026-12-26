using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

/// <summary>The finale's "last call" moment (design-doc.md 6, round 3).</summary>
public sealed class LastCallTests
{
    [Fact]
    public void LastCall_IsRaisedOnce_WithTheFinalRevealOfRoundThree()
    {
        var rig = new Rig();

        PlayToResult(rig);

        LastCallShown last = Assert.Single(rig.Log.OfType<LastCallShown>());
        int at = rig.Log.IndexOf(last);
        RevealShown reveal = Assert.IsType<RevealShown>(rig.Log[at - 1]);
        Assert.Equal(reveal.At, last.At);
        Assert.Same(rig.Log.OfType<RevealShown>().Last(), reveal);
        Assert.Equal(2, rig.Log.Take(at).OfType<RoundEnded>().Count());
    }

    [Fact]
    public void LastCall_ComesAgainInTheNextSession()
    {
        var rig = new Rig();
        PlayToResult(rig);
        rig.RunUntil(Phase.Attract);

        PlayToResult(rig);

        Assert.Equal(2, rig.Log.OfType<LastCallShown>().Count());
    }

    [Fact]
    public void LastCall_HasItsBannerText() => Assert.Equal("LAST CALL", Strings.Get("UI_LAST_CALL"));

    private static void PlayToResult(Rig rig)
    {
        rig.DriveTo(Phase.RoundLive);
        rig.RunUntil(Phase.Result);
    }
}

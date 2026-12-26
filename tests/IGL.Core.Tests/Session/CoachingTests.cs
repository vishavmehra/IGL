using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

/// <summary>Round 1 coaching names the zone to call and the site to defend.</summary>
public sealed class CoachingTests
{
    private static Rig RoundOne(ulong seed = 7)
    {
        var rig = new Rig(seed: seed);
        rig.DriveTo(Phase.RoundLive);
        return rig;
    }

    [Fact]
    public void Each_enemy_is_named_the_moment_it_shows_until_one_is_called_correctly()
    {
        var rig = RoundOne();

        var first = rig.NextReveal().Reveal.Source.Zone;
        Assert.Equal(first, rig.View.HintZone);
        rig.Press();
        Assert.Equal(first, rig.View.HintZone);                // still there while the player talks
        var second = rig.NextReveal().Reveal.Source.Zone;
        Assert.Equal(second, rig.View.HintZone);
        Assert.Equal(2, rig.Log.OfType<HintRequested>().Count(h => h.HintId == Strings.HintSayZone));

        rig.Say(Rig.Words(second));
        Assert.Null(rig.View.HintZone);
        Assert.DoesNotContain(Strings.HintSayZone, rig.View.Hints);
    }

    [Fact]
    public void No_more_zone_coaching_after_the_first_correct_call()
    {
        var rig = RoundOne();
        rig.Say(Rig.Words(rig.NextReveal().Reveal.Source.Zone));

        rig.RunUntil(Phase.RoundResolve);

        Assert.Single(rig.Log.OfType<HintRequested>(), h => h.HintId == Strings.HintSayZone);
    }

    [Fact]
    public void The_zone_hint_goes_when_the_call_could_no_longer_count()
    {
        var rig = RoundOne();
        var reveal = rig.NextReveal().Reveal;

        rig.RunUntil(() => rig.Now >= reveal.HiddenAt + rig.Cfg.LateCallGrace);

        Assert.Null(rig.View.HintZone);
    }

    [Theory]
    [InlineData(ZoneId.A_SITE)]
    [InlineData(ZoneId.B_SITE)]
    public void The_order_hint_names_the_attacked_site_after_the_last_reveal(ZoneId site)
    {
        ulong seed = 1;
        Rig rig = RoundOne(seed);
        while (rig.State.CurrentRound!.HitSite != site)
        {
            rig = RoundOne(++seed);
        }

        rig.NextReveal();
        Assert.Null(rig.View.HintSite);
        rig.RunUntil(() => rig.View.HintSite is not null);

        Assert.Equal(site, rig.View.HintSite);
        Assert.Equal(rig.State.CurrentRound!.Reveals.Count, rig.State.NextRevealIndex);
        rig.Say("rotate a");
        Assert.Null(rig.View.HintSite);
    }

    [Fact]
    public void No_order_hint_for_a_player_who_has_already_given_one()
    {
        var rig = RoundOne();
        rig.Say("hold");

        rig.RunUntil(Phase.RoundResolve);

        Assert.DoesNotContain(rig.Log.OfType<HintRequested>(), h => h.HintId == Strings.HintGiveOrder);
    }

    [Theory]
    [InlineData(Strings.HintSayZone, false, ZoneId.B_MAIN, null, "SAY: B MAIN")]
    [InlineData(Strings.HintSayZone, true, ZoneId.B_MAIN, null, "PRESS 7 FOR B MAIN")]
    [InlineData(Strings.HintGiveOrder, false, null, ZoneId.B_SITE, "THEY'RE ATTACKING B. SAY: ROTATE B")]
    [InlineData(Strings.HintGiveOrder, true, null, ZoneId.A_SITE, "THEY'RE ATTACKING A. PRESS Q")]
    [InlineData(Strings.HintFake, false, null, null, "Blue = your team. Don't call them!")]
    public void Coach_text_names_the_zone_and_site(string id, bool keys, ZoneId? zone, ZoneId? site, string text) =>
        Assert.Equal(text, Strings.Coach(id, keys, zone, site));
}

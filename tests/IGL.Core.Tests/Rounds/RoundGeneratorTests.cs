using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;

namespace IGL.Core.Tests.Rounds;

public class RoundGeneratorTests
{
    private const int Seeds = 3000;
    private const double Eps = 1e-9;
    private static readonly Balance Cfg = new();
    private static readonly ArenaGraph Arena = new();

    private sealed record Sample(int Seed, DirectorParams Params, RoundScript Script, IReadOnlyList<ZoneId> Previous);

    /// <summary>Full three-round games over many seeds, with skill swept from 0 to 1.</summary>
    private static readonly IReadOnlyList<Sample> All = Games().ToList();

    private static IEnumerable<Sample> Games()
    {
        for (int seed = 0; seed < Seeds; seed++)
        {
            var rng = new SeededRng((ulong)seed);
            var state = DirectorState.Initial(Cfg) with { SkillEstimate = (seed % 101) / 100.0 };
            var sites = new List<ZoneId>();
            for (int round = 0; round < Cfg.RoundCount; round++)
            {
                var p = Director.Params(state, round, Cfg);
                var script = RoundGenerator.Generate(round, p, rng.Fork((ulong)round), Arena, sites, Cfg);
                yield return new Sample(seed, p, script, sites.ToArray());
                sites.Add(script.HitSite);
            }
        }
    }

    private static IEnumerable<RevealEvent> Enemies(RoundScript s) => s.Reveals.Where(r => !r.Friendly);

    [Fact]
    public void RotationAlwaysPossible()
    {
        Assert.All(All, x => Assert.True(
            x.Script.HitAt - Enemies(x.Script).Max(r => r.At) >= Cfg.RotationSeconds + 3.5 - Eps,
            $"seed {x.Seed} round {x.Script.Index}"));
    }

    [Fact]
    public void Generate_HitDelay_StaysInBalanceRange()
    {
        Assert.All(All, x => Assert.InRange(x.Script.HitAt - Enemies(x.Script).Max(r => r.At),
            Cfg.HitDelayAfterLastRevealMin - Eps, Cfg.HitDelayAfterLastRevealMax + Eps));
    }

    [Fact]
    public void Generate_Length_FitsRoundCapAndCoversEveryReveal()
    {
        Assert.All(All, x =>
        {
            Assert.Equal(x.Script.HitAt, x.Script.EndAt);
            Assert.True(x.Script.EndAt <= Cfg.RoundMaxSeconds);
            Assert.All(x.Script.Reveals, r => Assert.True(r.At + r.Window < x.Script.HitAt));
        });
    }

    [Fact]
    public void Generate_Reveals_AreSortedSpacedAndNeverTooOverlapped()
    {
        Assert.All(All, x =>
        {
            var reveals = x.Script.Reveals;
            Assert.Equal(Cfg.FirstRevealAt, reveals[0].At);
            double allowed = x.Script.Index < 2 ? 0 : Cfg.OverlapAllowedRound3;
            for (int i = 1; i < reveals.Count; i++)
            {
                Assert.Equal(x.Params.Gap, reveals[i].At - reveals[i - 1].At, 9);
                Assert.True(reveals[i - 1].At + reveals[i - 1].Window - reveals[i].At <= allowed + Eps);
            }
        });
    }

    [Fact]
    public void Generate_CountsAndWindows_FollowTheDirector()
    {
        Assert.All(All, x => Assert.All(x.Script.Reveals, r =>
        {
            Assert.InRange(r.Count, 1, x.Params.MaxPerReveal);
            Assert.Equal(x.Params.RevealWindow, r.Window);
        }));
        Assert.Equal(Enumerable.Range(1, Cfg.MaxSilhouettesPerReveal),
            All.SelectMany(x => x.Script.Reveals).Select(r => r.Count).Distinct().Order());
    }

    [Fact]
    public void Generate_Enemies_ComeDownTheSiteApproachesPlusLurkers()
    {
        Assert.All(All, x =>
        {
            int index = x.Script.Index;
            var approach = Arena.ApproachZones(x.Script.HitSite);
            var onPath = Enemies(x.Script).Where(r => approach.Contains(r.Zone)).ToList();
            var lurkers = Enemies(x.Script).Where(r => Arena.LurkerZones.Contains(r.Zone)).ToList();
            Assert.Equal(Cfg.PathRevealsPerRound[index], onPath.Count);
            Assert.Equal(Cfg.LurkersPerRound[index], lurkers.Count);
            Assert.Equal(Enemies(x.Script).Count(), onPath.Count + lurkers.Count);
        });
    }

    [Fact]
    public void Generate_PathReveals_PickTheirApproachIndependently()
    {
        foreach (var site in new[] { ZoneId.A_SITE, ZoneId.B_SITE })
        {
            var approach = Arena.ApproachZones(site);
            var paths = All.Where(x => x.Script.HitSite == site)
                .Select(x => Enemies(x.Script).Where(r => !Arena.LurkerZones.Contains(r.Zone))
                    .Select(r => r.Zone).ToList())
                .ToList();

            Assert.All(paths, path => Assert.All(path, zone => Assert.Contains(zone, approach)));
            Assert.Contains(paths, path => path.Distinct().Count() == 1);
            Assert.Contains(paths, path => path.Distinct().Count() > 1);
            Assert.All(approach, zone => Assert.Contains(paths, path => path.Contains(zone)));
        }
    }

    [Fact]
    public void Generate_Fakes_OnlyInRoundThreeOnTheOtherSitesApproach()
    {
        Assert.All(All, x =>
        {
            var fakes = x.Script.Reveals.Where(r => r.Friendly).ToList();
            Assert.True(fakes.Count <= (x.Script.Index == 2 ? 1 : 0));
            var other = x.Script.HitSite == ZoneId.A_SITE ? ZoneId.B_SITE : ZoneId.A_SITE;
            Assert.All(fakes, f => Assert.Contains(f.Zone, Arena.ApproachZones(other)));
        });

        // p runs from 0.20 to 0.45 over the sweep, so the rate sits near the middle.
        var last = All.Where(x => x.Script.Index == 2).ToList();
        Assert.InRange(last.Count(x => x.Script.Reveals.Any(r => r.Friendly)) / (double)last.Count, 0.27, 0.38);
    }

    [Fact]
    public void Generate_HitSite_NeverRepeatsBeyondTheStreakLimit()
    {
        Assert.All(All, x =>
        {
            Assert.Contains(x.Script.HitSite, new[] { ZoneId.A_SITE, ZoneId.B_SITE });
            if (x.Previous.Count >= Cfg.SameSiteMaxStreak)
            {
                Assert.Contains(x.Previous.TakeLast(Cfg.SameSiteMaxStreak), s => s != x.Script.HitSite);
            }
        });
    }

    [Theory]
    [InlineData(ZoneId.A_SITE, ZoneId.B_SITE)]
    [InlineData(ZoneId.B_SITE, ZoneId.A_SITE)]
    public void Generate_FullStreak_ForcesTheOtherSite(ZoneId repeated, ZoneId expected)
    {
        for (int seed = 0; seed < 200; seed++)
        {
            var script = RoundGenerator.Generate(2, Director.Params(DirectorState.Initial(Cfg), 2, Cfg),
                new SeededRng((ulong)seed), Arena, new[] { repeated, repeated }, Cfg);
            Assert.Equal(expected, script.HitSite);
        }
    }

    [Fact]
    public void Generate_ManySeeds_UseBothSitesAndEveryZoneTheyShould()
    {
        foreach (var site in new[] { ZoneId.A_SITE, ZoneId.B_SITE })
        {
            var rounds = All.Where(x => x.Script.HitSite == site).ToList();
            Assert.InRange(rounds.Count / (double)All.Count, 0.45, 0.55);
            Assert.All(Arena.ApproachZones(site), zone =>
                Assert.Contains(rounds, x => Enemies(x.Script).Any(r => r.Zone == zone)));
        }

        Assert.All(Arena.LurkerZones, zone =>
            Assert.Contains(All, x => x.Script.Reveals.Any(r => r.Zone == zone)));

        // The extra reveal must be able to land anywhere in the order, not only at the end.
        Assert.All(Enumerable.Range(0, 3), slot =>
        {
            Assert.Contains(All, x => x.Script.Index == 1 && Arena.LurkerZones.Contains(x.Script.Reveals[slot].Zone));
            Assert.Contains(All, x => x.Script.Index == 2 && x.Script.Reveals.Count == 3 && x.Script.Reveals[slot].Friendly);
        });
    }

    [Fact]
    public void Generate_SameSeed_GivesIdenticalScript()
    {
        var again = Games().ToList();
        for (int i = 0; i < All.Count; i++)
        {
            var (a, b) = (All[i].Script, again[i].Script);
            Assert.Equal(a.Reveals, b.Reveals);
            Assert.Equal((a.Index, a.HitSite, a.HitAt, a.EndAt, a.Seed), (b.Index, b.HitSite, b.HitAt, b.EndAt, b.Seed));
        }

        Assert.True(All.Select(x => x.Script.Seed).Distinct().Count() > All.Count * 0.99);
    }
}

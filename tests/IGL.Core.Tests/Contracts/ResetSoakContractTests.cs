using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Tests.Session;
using IGL.Core.Voice;
using Xunit.Abstractions;

namespace IGL.Core.Tests.Contracts;

/// <summary>Runs alone: the managed-heap reading is process-wide.</summary>
[CollectionDefinition(nameof(RunsAlone), DisableParallelization = true)]
public sealed class RunsAlone;

/// <summary>AT-07: one engine, 50 sessions of every kind, fresh after each; memory growth under 20 MB.</summary>
[Collection(nameof(RunsAlone))]
public sealed class ResetSoakContractTests(ITestOutputHelper output)
{
    private enum Kind { Good, Silent, Abandoned, Keyboard, StaffReset }

    [Fact]
    public void Fifty_sessions_in_one_engine_each_leave_a_fresh_state()
    {
        var rig = new Rig();
        long atTen = 0;

        for (int session = 1; session <= 50; session++)
        {
            var kind = (Kind)(session % 5);
            Play(rig, kind, session);

            Assert.Equal(Phase.Attract, rig.Phase);
            Assert.Single(rig.Log.OfType<ResetCompleted>());
            var fresh = new SessionState(rig.Cfg, rig.State.Seed, rig.State.Rng, rig.State.KeyboardMode);
            Assert.Equal(ResetAfterPlayContractTests.Dump(fresh), ResetAfterPlayContractTests.Dump(rig.State));

            if (kind == Kind.Keyboard)
            {
                rig.Staff(StaffCommandId.ToggleKeyboardMode);
            }

            rig.Log.Clear();   // the harness's own record must not count as growth
            if (session == 10)
            {
                atTen = GC.GetTotalMemory(forceFullCollection: true);
            }
        }

        long grown = GC.GetTotalMemory(forceFullCollection: true) - atTen;
        output.WriteLine($"managed memory, session 10 to 50: {grown / 1024.0:F0} KB");
        Assert.True(grown < 20 * 1024 * 1024, $"grew {grown} bytes");
    }

    private static void Play(Rig rig, Kind kind, int session)
    {
        if (kind == Kind.Keyboard)
        {
            rig.Staff(StaffCommandId.ToggleKeyboardMode);
        }

        if (kind == Kind.StaffReset)
        {
            Phase[] phases = Enum.GetValues<Phase>().Where(p => p != Phase.Attract).ToArray();
            rig.DriveTo(phases[session / 5 % phases.Length]);
            rig.Say("mid");
            rig.Say("rotate b");
            rig.Staff(StaffCommandId.Reset);
            return;
        }

        rig.DriveTo(Phase.RoundLive);
        if (kind is Kind.Silent or Kind.Abandoned)
        {
            rig.RunUntil(Phase.Attract, keepAlive: kind == Kind.Silent);
            Assert.Equal(kind == Kind.Silent, rig.Log.OfType<SessionResult>().Any());
            return;
        }

        var called = new HashSet<int>();
        int ordered = -1;
        rig.RunUntil(() =>
        {
            if (rig.Phase == Phase.RoundLive)
            {
                ZoneId site = rig.State.CurrentRound!.HitSite;
                if (ordered != rig.View.RoundIndex)
                {
                    ordered = rig.View.RoundIndex;
                    OrderId order = site == ZoneId.A_SITE ? OrderId.ROTATE_A : OrderId.ROTATE_B;
                    Speak(rig, kind, null, order);
                }

                foreach (var reveal in rig.View.Reveals.Where(r => !r.Friendly && called.Add(r.Id)).ToArray())
                {
                    Speak(rig, kind, reveal.Zone, null);
                }
            }
            else if (rig.Phase == Phase.Initials)
            {
                rig.Send(new InitialsSubmitted(rig.Now, "ABC"));
            }

            return rig.Phase == Phase.Attract;
        });
        Assert.True(rig.Log.OfType<SessionResult>().Single().Score.CallsCorrect > 0);
    }

    private static void Speak(Rig rig, Kind kind, ZoneId? zone, OrderId? order)
    {
        if (kind == Kind.Keyboard)
        {
            rig.Send(new KeyboardCall(rig.Now, zone, null, order));
        }
        else
        {
            rig.Say(zone is ZoneId z ? Rig.Words(z) : order == OrderId.ROTATE_A ? "rotate a" : "rotate b");
        }
    }
}

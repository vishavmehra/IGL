using System.Text.Json;
using IGL.Core.Session;
using IGL.Core.Tests.Session;

namespace IGL.Core.Tests.Contracts;

/// <summary>Adds to Session/ResetContractTests: reset after arbitrary play, and what a reset may keep.</summary>
public sealed class ResetAfterPlayContractTests
{
    /// <summary>"Equals new" judged by behaviour: the next session cannot tell it was not the first boot.</summary>
    [Theory]
    [MemberData(nameof(ResetContractTests.AllPhases), MemberType = typeof(ResetContractTests))]
    public void After_reset_the_engine_plays_like_a_new_one(Phase phase)
    {
        var used = new Rig();
        used.DriveTo(phase);
        used.Staff(StaffCommandId.ClearBoard);                 // the board is meant to outlive a session
        used.Staff(StaffCommandId.Reset);
        var fresh = new Rig(seed: used.State.Seed);
        fresh.Store.Data.DailyHistory = used.Store.Data.DailyHistory;

        Assert.Equal(PlayFrom(fresh), PlayFrom(used));
    }

    [Theory]
    [MemberData(nameof(ResetContractTests.AllPhases), MemberType = typeof(ResetContractTests))]
    public void Forced_reset_from_every_phase_reports_once_and_drops_queued_input(Phase phase)
    {
        var rig = new Rig();
        rig.DriveTo(phase);

        rig.Engine.ForceReset("test");
        Assert.Equal(Phase.Attract, rig.Phase);
        Assert.Equal(0, rig.Now);
        var events = rig.Press();                              // stamped on the old clock

        Assert.Single(events.OfType<ResetCompleted>());
        Assert.Equal(Phase.Attract, rig.Phase);
    }

    [Fact]
    public void Random_sessions_leave_nothing_behind()
    {
        for (int seed = 0; seed < 40; seed++)
        {
            var rig = new Rig(seed: (ulong)seed);
            var player = new RandomPlayer(seed);
            for (int i = 0; i < 800; i++)
            {
                rig.Tick(player.Step(), player.Inputs(rig.Now));
            }

            rig.Staff(StaffCommandId.Reset);
            var expected = new SessionState(rig.Cfg, rig.State.Seed, rig.State.Rng, rig.State.KeyboardMode);

            Assert.Equal(Dump(expected), Dump(rig.State));
        }
    }

    [Fact]
    public void Only_keyboard_mode_survives_a_reset()
    {
        var rig = new Rig();
        rig.Staff(StaffCommandId.ToggleKeyboardMode);
        rig.DriveTo(Phase.RoundLive);

        rig.Staff(StaffCommandId.Reset);

        Assert.True(rig.State.KeyboardMode);
    }

    [Fact]
    public void Staff_reset_saves_nothing_and_ignores_the_rest_of_its_tick()
    {
        var rig = new Rig();
        rig.DriveTo(Phase.Initials);

        rig.Send(new StaffCommand(rig.Now, StaffCommandId.Reset), new InitialsSubmitted(rig.Now, "ABC"),
                 new ButtonPressed(rig.Now));

        Assert.Equal(Phase.Attract, rig.Phase);
        Assert.Equal(0, rig.Store.Saves);
    }

    // The generator is left out: Session/ResetContractTests compares its internals.
    internal static string Dump(SessionState state)
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        return string.Join("\n", typeof(SessionState).GetFields()
            .Where(f => f.Name != nameof(SessionState.Rng))
            .Select(f => f.Name + "=" + JsonSerializer.Serialize(f.GetValue(state), f.FieldType, options)));
    }

    private static string PlayFrom(Rig rig)
    {
        int seen = rig.Log.Count;
        rig.DriveTo(Phase.RoundLive);
        rig.Say("mid");
        rig.Say("rotate b");
        rig.RunUntil(Phase.Attract);
        var options = new JsonSerializerOptions { IncludeFields = true };
        return string.Join("\n", rig.Log.Skip(seen)
            .Select(e => e.GetType().Name + JsonSerializer.Serialize(e, e.GetType(), options)));
    }
}

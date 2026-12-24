using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using IGL.Core.Session;
using IGL.Core.Tests.Session;

namespace IGL.Core.Tests.Contracts;

/// <summary>Protected contract (testing.md 2): same seed and inputs give byte-identical event logs.</summary>
public sealed class DeterminismTests
{
    private const int Ticks = 3000;

    private static readonly JsonSerializerOptions Json = new()
    {
        IncludeFields = true,
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void SameSeedSameEvents(int seed)
    {
        string first = Play(new Rig(seed: (ulong)seed), seed);

        Assert.Contains(nameof(CallScored), first);
        Assert.Contains(nameof(FightResolved), first);
        Assert.Equal(Encoding.UTF8.GetBytes(first), Encoding.UTF8.GetBytes(Play(new Rig(seed: (ulong)seed), seed)));
    }

    [Fact]
    public void A_different_seed_gives_a_different_log() =>
        Assert.NotEqual(Play(new Rig(seed: 1), 5), Play(new Rig(seed: 2), 5));

    /// <summary>Static mutable state would let one engine disturb another.</summary>
    [Fact]
    public void Engines_running_side_by_side_do_not_affect_each_other()
    {
        string alone = Play(new Rig(seed: 9), 9);
        var a = new Rig(seed: 9);
        var other = new Rig(seed: 10);
        var player = new RandomPlayer(9);
        var noise = new RandomPlayer(10);
        var log = new StringBuilder();

        for (int i = 0; i < Ticks; i++)
        {
            Append(log, a, player);
            other.Tick(noise.Step(), noise.Inputs(other.Now));
        }

        Assert.Equal(alone, log.ToString());
    }

    [Fact]
    public void The_machine_language_does_not_change_the_log()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string invariant = Play(new Rig(seed: 3), 3);
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");   // dotless i breaks careless lower-casing

            Assert.Equal(invariant, Play(new Rig(seed: 3), 3));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static string Play(Rig rig, int inputSeed)
    {
        var player = new RandomPlayer(inputSeed);
        var log = new StringBuilder();
        for (int i = 0; i < Ticks; i++)
        {
            Append(log, rig, player);
        }

        return log.ToString();
    }

    private static void Append(StringBuilder log, Rig rig, RandomPlayer player)
    {
        foreach (GameEvent e in rig.Tick(player.Step(), player.Inputs(rig.Now)))
        {
            log.Append(e.GetType().Name).Append(JsonSerializer.Serialize(e, e.GetType(), Json)).Append('\n');
        }
    }
}

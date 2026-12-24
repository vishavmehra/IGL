using IGL.Core.Infra;

namespace IGL.Core.Tests.Infra;

public class SeededRngTests
{
    [Fact]
    public void Matches_the_pcg32_reference_output()
    {
        // pcg32-demo, seed 42, sequence 54.
        var rng = new SeededRng(42, 54);
        var got = Enumerable.Range(0, 6).Select(_ => rng.NextUInt32()).ToArray();
        Assert.Equal(new uint[] { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e }, got);
    }

    [Fact]
    public void Same_seed_gives_same_sequence()
    {
        var a = new SeededRngFactory().Create(7);
        var b = new SeededRngFactory().Create(7);
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(a.NextDouble(), b.NextDouble());
        }
    }

    [Fact]
    public void Outputs_stay_in_range()
    {
        var rng = new SeededRng(1);
        for (int i = 0; i < 10_000; i++)
        {
            Assert.InRange(rng.NextDouble(), 0.0, 0.9999999999999999);
            Assert.InRange(rng.Next(3), 0, 2);
        }
    }

    [Fact]
    public void Next_rejects_a_non_positive_max() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new SeededRng(1).Next(0));

    [Fact]
    public void Fork_ignores_how_much_the_parent_has_drawn()
    {
        var fresh = new SeededRng(9);
        var used = new SeededRng(9);
        used.NextDouble();
        Assert.Equal(fresh.Fork(3).NextDouble(), used.Fork(3).NextDouble());
    }

    [Fact]
    public void Fork_does_not_advance_the_parent()
    {
        var forked = new SeededRng(9);
        forked.Fork(1);
        Assert.Equal(new SeededRng(9).NextDouble(), forked.NextDouble());
    }

    [Fact]
    public void Forks_with_different_salts_differ() =>
        Assert.NotEqual(new SeededRng(9).Fork(1).NextDouble(), new SeededRng(9).Fork(2).NextDouble());
}

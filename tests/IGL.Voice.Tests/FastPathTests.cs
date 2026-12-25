using IGL.Core.Config;
using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public class FastPathTests
{
    [Theory]
    [InlineData("rotate b")]
    [InlineData("hold")]
    [InlineData("push mid")]
    [InlineData("fall back")]
    [InlineData("stack a")]
    public void A_bare_order_fires_once_when_stable(string text)
    {
        var path = new FastPath(0.15);
        Assert.Null(path.Push(text, 1.0));
        Assert.Null(path.Push(text, 1.1));
        Assert.Equal(text, path.Push(text, 1.15));
        Assert.Null(path.Push(text, 2.0));
        Assert.Null(path.Push("hold", 3.0));
    }

    [Theory]
    [InlineData("")]
    [InlineData("rotate")]
    [InlineData("two b main")]
    [InlineData("two mid hold")]
    [InlineData("two hold")]
    [InlineData("hold mid")]
    [InlineData("rotate b two")]
    [InlineData("enemies hold")]
    [InlineData("[unk] wait")]
    [InlineData("hold [unk]")]
    public void Anything_else_waits_for_the_final(string text)
    {
        var path = new FastPath(0.15);
        path.Push(text, 1.0);
        Assert.Null(path.Push(text, 5.0));
    }

    [Fact]
    public void A_change_restarts_the_wait()
    {
        var path = new FastPath(0.15);
        path.Push("go", 1.0);
        path.Push("go a", 1.1);
        Assert.Null(path.Push("go a", 1.2));
        Assert.Equal("go a", path.Push("go a", 1.3));
    }

    // Partials from the game for a spoken "rotate, rotate A" (seconds after the press).
    [Fact]
    public void A_repeated_rotate_is_not_mistaken_for_rotate_b()
    {
        var cfg = new Balance();
        var path = new FastPath(cfg.FastPathStableSeconds, cfg.FastPathRotateStableSeconds);
        var partials = new[] { (0.696, "rotate"), (0.932, "rotate b"), (1.141, "rotate rotate"), (1.401, "rotate rotate a") };
        var next = 0;
        var text = "";
        for (var now = 0.0; now < 2.5; now += 0.001) // the pipeline pushes the latest partial every frame
        {
            while (next < partials.Length && now >= partials[next].Item1) text = partials[next++].Item2;
            Assert.Null(path.Push(text, now));
        }
    }

    [Theory]
    [InlineData("rotate a")]
    [InlineData("rotate b")]
    [InlineData("go b")]
    public void A_rotate_order_waits_longer_than_other_orders(string text)
    {
        var path = new FastPath(0.15, 0.30);
        path.Push(text, 1.0);
        Assert.Null(path.Push(text, 1.29));
        Assert.Equal(text, path.Push(text, 1.30));
    }

    [Fact]
    public void Reset_allows_the_next_utterance()
    {
        var path = new FastPath(0.15);
        path.Push("hold", 1.0);
        path.Push("hold", 1.2);
        path.Reset();
        Assert.Null(path.Push("hold", 2.0));
        Assert.Equal("hold", path.Push("hold", 2.2));
    }
}

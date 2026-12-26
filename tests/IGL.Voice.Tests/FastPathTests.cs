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
    public void A_repeated_rotate_is_not_mistaken_for_rotate_b() =>
        NeverFires((0.696, "rotate"), (0.932, "rotate b"), (1.141, "rotate rotate"), (1.401, "rotate rotate a"));

    // Partials from the game pipeline for a spoken "how much does the ticket cost".
    [Fact]
    public void Chatter_first_heard_as_hold_is_not_an_order() => NeverFires((0.65, "hold"), (0.88, "[unk]"));

    [Theory]
    [InlineData("hold")]
    [InlineData("fall back")]
    [InlineData("push mid")]
    [InlineData("rotate a")]
    [InlineData("rotate b")]
    public void Every_order_must_outlast_a_false_partial(string text)
    {
        var path = new FastPath(new Balance().FastPathStableSeconds);
        path.Push(text, 1.0);
        Assert.Null(path.Push(text, 1.29));
        Assert.Equal(text, path.Push(text, 1.30));
    }

    // "where is the toilet" gave a stable partial "wait" and then a final "[unk]" (B-07).
    [Fact]
    public void Wait_acts_only_on_the_final() => NeverFires((0.6, "wait"));

    private static void NeverFires(params (double At, string Text)[] partials)
    {
        var path = new FastPath(new Balance().FastPathStableSeconds);
        var next = 0;
        var text = "";
        for (var now = 0.0; now < 2.5; now += 0.001) // the pipeline pushes the latest partial every frame
        {
            while (next < partials.Length && now >= partials[next].At) text = partials[next++].Text;
            Assert.Null(path.Push(text, now));
        }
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

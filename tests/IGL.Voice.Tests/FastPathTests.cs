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

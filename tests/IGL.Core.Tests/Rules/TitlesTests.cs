using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Core.Tests.Rules;

public class TitlesTests
{
    private static readonly Balance Cfg = new();

    [Theory]
    [InlineData(-200, "FRESH RECRUIT")]
    [InlineData(799, "FRESH RECRUIT")]
    [InlineData(800, "ROOKIE IGL")]
    [InlineData(1499, "ROOKIE IGL")]
    [InlineData(1500, "SHOTCALLER")]
    [InlineData(2299, "SHOTCALLER")]
    [InlineData(2300, "STRAT GENIUS")]
    [InlineData(2999, "STRAT GENIUS")]
    [InlineData(3000, "PRO COMMS")]
    [InlineData(3599, "PRO COMMS")]
    [InlineData(3600, "SKY CAPTAIN")]
    public void TextFor_BandBoundaries_MatchContent(int score, string expected)
    {
        Assert.Equal(expected, Titles.TextFor(score, Cfg));
        Assert.Equal(expected, Strings.Get(Titles.IdFor(score, Cfg)));
    }
}

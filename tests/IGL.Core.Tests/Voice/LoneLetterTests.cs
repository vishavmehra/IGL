using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Voice;

/// <summary>A bare "a" or "b" names a site only with support (docs/voice-pipeline.md 3).</summary>
public sealed class LoneLetterTests
{
    private static readonly Balance Cfg = new();

    [Theory]
    [InlineData("b fall back", ZoneId.B_SITE, OrderId.FALL_BACK)]   // last word of the call, then an order
    [InlineData("a rotate b", ZoneId.A_SITE, OrderId.ROTATE_B)]
    public void Parse_LetterRightBeforeAnOrder_IsTheSite(string text, ZoneId zone, OrderId order)
    {
        ParsedUtterance u = CallParser.Parse(text, 0.9f, Cfg);

        Assert.Equal(zone, u.Zone);
        Assert.Equal(order, u.Order);
    }

    [Theory]
    [InlineData("fall back a please")]
    [InlineData("rotate b a lot")]
    public void Parse_LetterAfterAnOrderInTheMiddleOfTalk_IsNotASite(string text)
    {
        ParsedUtterance u = CallParser.Parse(text, 0.9f, Cfg);

        Assert.Null(u.Zone);
        Assert.NotNull(u.Order);
    }

    [Fact]
    public void Parse_LetterAfterOnInTheMiddleOfTalk_IsTheSite() =>
        Assert.Equal(ZoneId.A_SITE, CallParser.Parse("on a right now", 0.9f, Cfg).Zone);

    [Theory]
    [InlineData("a nice one")]         // an article opening ordinary talk
    [InlineData("b there soon")]
    public void Parse_LetterOpeningOrdinaryTalk_IsNotASite(string text) =>
        Assert.Null(CallParser.Parse(text, 0.9f, Cfg).Zone);
}

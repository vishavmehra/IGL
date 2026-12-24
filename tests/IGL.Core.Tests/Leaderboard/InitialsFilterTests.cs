using IGL.Core.Config;
using IGL.Core.Leaderboard;

namespace IGL.Core.Tests.Leaderboard;

public class InitialsFilterTests
{
    private readonly Balance _cfg = new();

    [Theory]
    [InlineData("rkm", "RKM")]
    [InlineData(" j.x-t ", "JXT")]
    [InlineData("abcdef", "ABC")]
    [InlineData("é!_", "")]
    [InlineData("", "")]
    public void Normalise_RawText_KeepsUpperAlphanumerics(string raw, string expected) =>
        Assert.Equal(expected, InitialsFilter.Normalise(raw, _cfg));

    [Theory]
    [InlineData("RKM")]
    [InlineData("JXT")]
    [InlineData("ABC")]
    [InlineData("ANU")]
    [InlineData("BOB")]
    [InlineData("DAS")]
    [InlineData("SAM")]
    [InlineData("C9F")]
    [InlineData("007")]
    [InlineData("A")]
    [InlineData("VM")]
    public void IsAllowed_OrdinaryInitials_True(string initials) =>
        Assert.True(InitialsFilter.IsAllowed(initials, _cfg));

    [Theory]
    [InlineData("ASS")]
    [InlineData("A55")]
    [InlineData("455")]
    [InlineData("FUK")]
    [InlineData("FAG")]
    [InlineData("F4G")]
    [InlineData("N1G")]
    [InlineData("J3W")]
    [InlineData("KKK")]
    [InlineData("C0K")]
    [InlineData("5EX")]
    public void IsAllowed_BlockedOrLookAlike_False(string initials) =>
        Assert.False(InitialsFilter.IsAllowed(initials, _cfg));

    [Theory]
    [InlineData("")]
    [InlineData("ABCD")]
    [InlineData("ab")]
    [InlineData("A B")]
    [InlineData("A!")]
    public void IsAllowed_BadShape_False(string initials) =>
        Assert.False(InitialsFilter.IsAllowed(initials, _cfg));
}

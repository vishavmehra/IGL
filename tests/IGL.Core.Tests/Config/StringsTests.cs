using IGL.Core.Config;
using Xunit;

namespace IGL.Core.Tests.Config;

public class StringsTests
{
    [Theory]
    [InlineData(Strings.HintSayZone, Strings.HintSayZoneKeys)]
    [InlineData(Strings.HintGiveOrder, Strings.HintGiveOrderKeys)]
    [InlineData(Strings.HintCounts, Strings.HintCountsKeys)]
    public void ForKeyboard_HintThatAsksForSpeech_AsksForAKeyInstead(string spoken, string keys)
    {
        Assert.Equal(keys, Strings.ForKeyboard(spoken));
        Assert.DoesNotContain("Say", Strings.Get(keys));
        Assert.True(Strings.Get(keys).Length <= 40, Strings.Get(keys));
    }

    [Theory]
    [InlineData(Strings.HintFake)]
    [InlineData(Strings.UiSpam)]
    public void ForKeyboard_TextWithoutSpeech_IsUnchanged(string id)
    {
        Assert.Equal(id, Strings.ForKeyboard(id));
    }
}

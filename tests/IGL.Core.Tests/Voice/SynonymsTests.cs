using IGL.Core.Arena;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Voice;

public class SynonymsTests
{
    [Fact]
    public void Tables_EveryZoneAndOrder_HasASpokenForm()
    {
        Assert.Equal(Enum.GetValues<ZoneId>(), Synonyms.ZonePhrases.Select(z => z.Zone).Distinct().Order());
        Assert.Equal(Enum.GetValues<OrderId>(), Synonyms.OrderPhrases.Select(o => o.Order).Distinct().Order());
    }

    [Fact]
    public void Tables_Phrases_AreUniqueAcrossZonesAndOrders()
    {
        var all = Synonyms.ZonePhrases.Select(z => z.Phrase)
            .Concat(Synonyms.OrderPhrases.Select(o => o.Phrase)).ToList();

        Assert.Equal(all.Count, all.Distinct().Count());
    }

    [Fact]
    public void Counts_Words_MapToDocumentedValues() =>
        Assert.Equal("five=5 four=4 full=5 one=1 solo=1 stack=5 three=3 two=2",
            string.Join(" ", Synonyms.Counts.OrderBy(c => c.Key, StringComparer.Ordinal)
                .Select(c => $"{c.Key}={c.Value}")));

    [Fact]
    public void Fillers_AreNeverCountsOrZones()
    {
        Assert.DoesNotContain("a", Synonyms.Fillers);
        Assert.Empty(Synonyms.Fillers.Intersect(Synonyms.Counts.Keys));
        Assert.Empty(Synonyms.Fillers.Intersect(Synonyms.ZonePhrases.Select(z => z.Phrase)));
    }

    [Theory]
    [InlineData("Two  MIDDLE", "two mid")]
    [InlineData("the vents", "the vent")]
    [InlineData("[unk] long a [UNK]", "long a")]
    [InlineData("stack a, fall back.", "stack a fall back")]
    [InlineData("", "")]
    public void Tokenise_Text_ReturnsCanonicalTokens(string text, string expected) =>
        Assert.Equal(expected, string.Join(" ", Synonyms.Tokenise(text)));
}

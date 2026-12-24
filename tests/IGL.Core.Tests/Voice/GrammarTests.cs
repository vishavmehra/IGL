using System.Text.Json;
using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Voice;

public class GrammarTests
{
    // The docs name no number; this catches a table change that multiplies the grammar.
    private const int PhraseBudget = 400;

    // Canonical tokens from voice-pipeline.md 3.1.
    private const string CanonicalTokens =
        "one two three four five solo full stack a b long short site mid middle tower garden main vent " +
        "rotate go push take hold stay wait fall back retake everyone " +
        "enemy enemies guys they're there on at in spotted one's";

    [Fact]
    public void Phrases_AreDistinctWithinBudgetAndIncludeUnknown()
    {
        var phrases = Grammar.Phrases();

        Assert.Equal(phrases.Count, phrases.Distinct().Count());
        Assert.InRange(phrases.Count, 1, PhraseBudget);
        Assert.Contains(Grammar.Unknown, phrases);
    }

    [Fact]
    public void Phrases_ReachEveryCanonicalToken()
    {
        var words = Grammar.Phrases().SelectMany(p => p.Split(' ')).ToHashSet();

        Assert.All(CanonicalTokens.Split(' '), t => Assert.Contains(t, words));
    }

    [Fact]
    public void Phrases_EachIsRecognisedOrABareCountOrFiller()
    {
        var cfg = new Balance();
        var bare = Synonyms.Counts.Keys.Concat(Synonyms.Fillers).Append(Grammar.Unknown).ToHashSet();

        Assert.All(Grammar.Phrases().Where(p => !bare.Contains(p)),
            p => Assert.False(CallParser.Parse(p, 1f, cfg).Unrecognised, p));
    }

    [Fact]
    public void Phrases_ZoneAndCountPhrases_KeepBothParts()
    {
        var cfg = new Balance();
        foreach (var zone in Synonyms.ZonePhrases)
        {
            foreach (var (word, value) in Synonyms.Counts)
            {
                foreach (var phrase in new[] { $"{word} {zone.Phrase}", $"{zone.Phrase} {word}" })
                {
                    // "stack a" and "stack b" are orders, so they are listed as such and not as counted calls.
                    if (!Grammar.Phrases().Contains(phrase) || Synonyms.OrderPhrases.Any(o => o.Phrase == phrase)) continue;
                    var u = CallParser.Parse(phrase, 1f, cfg);
                    Assert.True((u.Zone, u.Count, u.Order) == (zone.Zone, value, null), phrase);
                }
            }
        }
    }

    [Fact]
    public void Phrases_StackBeforeALetterZone_IsLeftToTheOrder()
    {
        Assert.Contains("stack a", Grammar.Phrases());
        Assert.DoesNotContain("stack b main", Grammar.Phrases());
        Assert.Contains("b main stack", Grammar.Phrases());
    }

    [Fact]
    public void Json_IsAnArrayOfThePhrases()
    {
        var json = Grammar.Json();

        Assert.Equal(Grammar.Phrases(), JsonSerializer.Deserialize<string[]>(json));
        Assert.Contains("\"they're\"", json);
    }
}

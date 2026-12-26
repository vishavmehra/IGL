using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;

namespace IGL.Core.Voice;

public static class CallParser
{
    private static readonly (string[] Words, OrderId Order)[] Orders = Synonyms.OrderPhrases
        .Select(o => (Synonyms.Tokenise(o.Phrase).ToArray(), o.Order))
        .ToArray();

    // "on a" and "the vent" are left out: the last word already matches, and keeping them would
    // let "on a" win over "a long" in "on a long".
    private static readonly (string[] Words, ZoneId Zone)[] Zones = Synonyms.ZonePhrases
        .Select(z => (Synonyms.Tokenise(z.Phrase).ToArray(), z.Zone))
        .Where(z => z.Item1.Length == 1 || (z.Item1[0] != "on" && z.Item1[0] != "the"))
        .ToArray();

    public static ParsedUtterance Parse(string text, float confidence, Balance cfg)
    {
        var unrecognised = new ParsedUtterance(null, null, null, text, confidence, true);
        // Written as a negation so that NaN is rejected too.
        if (!(confidence >= (float)cfg.MinConfidence)) return unrecognised;

        // Order words are blanked rather than removed, so their neighbours never join into a zone.
        var words = Synonyms.Tokenise(text).ToArray<string?>();
        var order = TakeOrders(words);
        // A lone letter comes last: "at" is often heard as "a", as in "three a tower".
        // It also needs a sentence the grammar fully covers: background talk comes out as "the [unk] a".
        var clean = !text.Contains(Grammar.Unknown, StringComparison.Ordinal);
        var zone = FindZone(words, 2) ?? FindZone(words, 1, loneLetters: false) ?? FindZone(words, 1, loneLetters: clean);
        if (zone is null && order is null) return unrecognised;

        var count = zone is null ? null : FindCount(words);
        return new ParsedUtterance(count, zone, order, text, confidence, false);
    }

    /// <summary>Blanks every order phrase; the longest, then earliest spoken, is the order.</summary>
    private static OrderId? TakeOrders(string?[] words)
    {
        var found = Orders
            .Select(o => (o.Words, o.Order, At: IndexOf(words, o.Words)))
            .Where(o => o.At >= 0)
            .OrderByDescending(o => o.Words.Length).ThenBy(o => o.At)
            .ToArray();
        OrderId? chosen = null;
        foreach (var (phrase, order, _) in found)
        {
            // A longer phrase may already have used these words ("fall back" covers "back").
            for (var at = IndexOf(words, phrase); at >= 0; at = IndexOf(words, phrase))
            {
                chosen ??= order;
                Array.Clear(words, at, phrase.Length);
            }
        }
        return chosen;
    }

    private static ZoneId? FindZone(string?[] words, int length, bool loneLetters = true)
    {
        for (var i = 0; i + length <= words.Length; i++)
        {
            foreach (var (phrase, zone) in Zones)
            {
                if (phrase.Length != length || !Matches(words, i, phrase)) continue;
                if (phrase is ["a"] or ["b"] && !(loneLetters && IsBareSiteAllowed(words, i))) continue;
                return zone;
            }
        }
        return null;
    }

    // A lone letter is easily misheard (and "a" is also an article), so it needs support.
    private static bool IsBareSiteAllowed(string?[] words, int i) =>
        i == words.Length - 1 || words[i + 1] is null || IsCount(words[i + 1])
        || (i > 0 && (words[i - 1] == "on" || IsCount(words[i - 1])));

    private static int? FindCount(string?[] words)
    {
        foreach (var word in words)
        {
            if (word is not null && Synonyms.Counts.TryGetValue(word, out var value)) return value;
        }
        return null;
    }

    private static bool IsCount(string? word) => word is not null && Synonyms.Counts.ContainsKey(word);

    private static int IndexOf(string?[] words, string[] phrase)
    {
        for (var i = 0; i + phrase.Length <= words.Length; i++)
        {
            if (Matches(words, i, phrase)) return i;
        }
        return -1;
    }

    private static bool Matches(string?[] words, int at, string[] phrase)
    {
        for (var j = 0; j < phrase.Length; j++)
        {
            if (words[at + j] != phrase[j]) return false;
        }
        return true;
    }
}

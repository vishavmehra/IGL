using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;

namespace IGL.Core.Voice;

/// <summary>The one table of spoken forms; Grammar and CallParser both read it.</summary>
public static class Synonyms
{
    // An array, not the dictionary, fixes the order so the generated grammar never varies.
    private static readonly (string Word, int Value)[] CountWords =
    {
        ("one", 1), ("two", 2), ("three", 3), ("four", 4), ("five", 5),
        ("solo", 1), ("full", 5), ("stack", 5),
    };

    // Accent and habit variants that mean exactly the same as a canonical word.
    private static readonly Dictionary<string, string> WordMap = new(StringComparer.Ordinal)
    {
        ["middle"] = "mid",
        ["vents"] = "vent",
    };

    private static readonly char[] Punctuation = { '.', ',', '!', '?', ';', ':', '"' };

    internal static IReadOnlyList<string> CountOrder { get; } =
        Array.AsReadOnly(CountWords.Select(c => c.Word).ToArray());

    public static IReadOnlyDictionary<string, int> Counts { get; } =
        CountWords.ToDictionary(c => c.Word, c => c.Value, StringComparer.Ordinal);

    public static IReadOnlyList<ZonePhrase> ZonePhrases { get; } = Array.AsReadOnly(new ZonePhrase[]
    {
        new("a long", ZoneId.A_LONG), new("long a", ZoneId.A_LONG),
        new("a short", ZoneId.A_SHORT), new("short a", ZoneId.A_SHORT),
        new("a site", ZoneId.A_SITE), new("a", ZoneId.A_SITE), new("on a", ZoneId.A_SITE),
        new("mid", ZoneId.MID), new("middle", ZoneId.MID),
        new("tower", ZoneId.TOWER),
        new("garden", ZoneId.GARDEN),
        new("b main", ZoneId.B_MAIN), new("main b", ZoneId.B_MAIN),
        new("b site", ZoneId.B_SITE), new("b", ZoneId.B_SITE), new("on b", ZoneId.B_SITE),
        new("vent", ZoneId.VENT), new("vents", ZoneId.VENT), new("the vent", ZoneId.VENT),
    });

    public static IReadOnlyList<OrderPhrase> OrderPhrases { get; } = Array.AsReadOnly(new OrderPhrase[]
    {
        new("rotate a", OrderId.ROTATE_A), new("go a", OrderId.ROTATE_A),
        new("stack a", OrderId.ROTATE_A), new("everyone a", OrderId.ROTATE_A),
        new("rotate b", OrderId.ROTATE_B), new("go b", OrderId.ROTATE_B),
        new("stack b", OrderId.ROTATE_B), new("everyone b", OrderId.ROTATE_B),
        new("hold", OrderId.HOLD), new("stay", OrderId.HOLD), new("wait", OrderId.HOLD),
        new("push mid", OrderId.PUSH_MID), new("take mid", OrderId.PUSH_MID),
        new("fall back", OrderId.FALL_BACK), new("retake", OrderId.FALL_BACK), new("back", OrderId.FALL_BACK),
    });

    public static IReadOnlyList<string> Fillers { get; } = Array.AsReadOnly(new[]
    {
        "enemy", "enemies", "guys", "guy", "they're", "there", "on", "at", "in", "spotted", "one's",
    });

    public static IReadOnlyList<string> Tokenise(string text)
    {
        var tokens = new List<string>();
        foreach (var raw in text.ToLowerInvariant().Replace('\u2019', '\'')
                     .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            // Typed and test input carries punctuation that the recogniser never produces.
            var word = raw.Trim(Punctuation);
            if (word.Length == 0 || word == Grammar.Unknown) continue;
            tokens.Add(WordMap.TryGetValue(word, out var canonical) ? canonical : word);
        }
        return tokens;
    }
}

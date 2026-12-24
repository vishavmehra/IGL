using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace IGL.Core.Voice;

public static class Grammar
{
    public const string Unknown = "[unk]";

    // Keeps apostrophes ("they're") literal: the recogniser gets the words, not \u0027 escapes.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly IReadOnlyList<string> All = Build();

    public static IReadOnlyList<string> Phrases() => All;

    // VERIFY IN VOSK: grammar format and size limits, and that listed phrases can be chained in one
    // utterance ("two vent rotate b") since call+order combinations are not listed one by one.
    public static string Json() => JsonSerializer.Serialize(All, JsonOptions);

    private static IReadOnlyList<string> Build()
    {
        var phrases = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Add(string phrase)
        {
            if (seen.Add(phrase)) phrases.Add(phrase);
        }

        foreach (var zone in Synonyms.ZonePhrases) Add(zone.Phrase);
        foreach (var count in Synonyms.CountOrder)
        {
            foreach (var zone in Synonyms.ZonePhrases)
            {
                // "stack b main" would be heard as the order "stack b", dropping the call.
                if (!StartsWithOrder($"{count} {zone.Phrase}")) Add($"{count} {zone.Phrase}");
                Add($"{zone.Phrase} {count}");
            }
        }
        foreach (var order in Synonyms.OrderPhrases) Add(order.Phrase);
        // Bare words let the recogniser hear counts and fillers in any position.
        foreach (var count in Synonyms.CountOrder) Add(count);
        foreach (var filler in Synonyms.Fillers) Add(filler);
        Add(Unknown);
        return Array.AsReadOnly(phrases.ToArray());
    }

    private static bool StartsWithOrder(string phrase) =>
        Synonyms.OrderPhrases.Any(o => $"{phrase} ".StartsWith($"{o.Phrase} ", StringComparison.Ordinal));
}

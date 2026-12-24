using System;
using System.Collections.Generic;

namespace IGL.Core.Voice;

/// <summary>The one table of spoken forms; Grammar and CallParser both read it.</summary>
public static class Synonyms
{
    public static IReadOnlyDictionary<string, int> Counts => throw new NotImplementedException();

    public static IReadOnlyList<ZonePhrase> ZonePhrases => throw new NotImplementedException();

    public static IReadOnlyList<OrderPhrase> OrderPhrases => throw new NotImplementedException();

    public static IReadOnlyList<string> Fillers => throw new NotImplementedException();

    public static IReadOnlyList<string> Tokenise(string text) => throw new NotImplementedException();
}

using System;
using System.Linq;
using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.Game.Speech.Signal;

/// <summary>A complete order heard while the button is still down, stable long enough to act on.</summary>
public sealed class FastPath
{
    // Only feeds the parser's confidence threshold, and a partial is passed in as certain.
    private static readonly Balance Defaults = new();

    // Background talk has produced a stable partial of this word ("where is the toilet"), and holding is
    // not urgent, so it waits for the final.
    private const string FinalOnly = "wait";

    private readonly double _stableSeconds;
    private string _partial = "";
    private double _since;
    private bool _fired;

    public FastPath(double stableSeconds) => _stableSeconds = stableSeconds;

    /// <summary>The text to act on, once per utterance; otherwise null.</summary>
    public string? Push(string partial, double now)
    {
        if (partial != _partial)
        {
            _partial = partial;
            _since = now;
        }
        // The tiny slack keeps a wait of exactly the stable time from losing to rounding.
        if (_fired || now - _since < _stableSeconds - 1e-9 || !IsBareOrder(partial)) return null;
        _fired = true;
        return partial;
    }

    public void Reset()
    {
        _partial = "";
        _since = 0;
        _fired = false;
    }

    // Nothing but the order: with a zone, a count or any other word, more of the sentence may follow.
    private static bool IsBareOrder(string text)
    {
        // The tokeniser drops [unk], but it stands for a word: "[unk] wait" is a sentence, not an order.
        if (text.Contains(Grammar.Unknown, StringComparison.Ordinal)) return false;
        var parsed = CallParser.Parse(text, 1f, Defaults);
        if (parsed.Order is not { } order || parsed.Zone is not null) return false;
        var words = Synonyms.Tokenise(text);
        if (words is [FinalOnly]) return false;
        return Synonyms.OrderPhrases.Any(p => p.Order == order && Synonyms.Tokenise(p.Phrase).SequenceEqual(words));
    }
}

using System;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.Game.Speech.Signal;

/// <summary>A complete order heard while the button is still down, stable long enough to act on.</summary>
public sealed class FastPath
{
    // Only feeds the parser's confidence threshold, and a partial is passed in as certain.
    private static readonly Balance Defaults = new();

    private readonly double _stableSeconds;
    private readonly double _rotateStableSeconds;
    private string _partial = "";
    private double _since;
    private bool _fired;

    public FastPath(double stableSeconds, double? rotateStableSeconds = null)
    {
        _stableSeconds = stableSeconds;
        _rotateStableSeconds = rotateStableSeconds ?? stableSeconds;
    }

    /// <summary>The text to act on, once per utterance; otherwise null.</summary>
    public string? Push(string partial, double now)
    {
        if (partial != _partial)
        {
            _partial = partial;
            _since = now;
        }
        if (_fired || BareOrder(partial) is not { } order) return null;
        // A half-spoken second "rotate" can pass for the letter B for a moment, so rotations wait longer.
        var wait = order is OrderId.ROTATE_A or OrderId.ROTATE_B ? _rotateStableSeconds : _stableSeconds;
        // The tiny slack keeps a wait of exactly the stable time from losing to rounding.
        if (now - _since < wait - 1e-9) return null;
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
    private static OrderId? BareOrder(string text)
    {
        // The tokeniser drops [unk], but it stands for a word: "[unk] wait" is a sentence, not an order.
        if (text.Contains(Grammar.Unknown, StringComparison.Ordinal)) return null;
        var parsed = CallParser.Parse(text, 1f, Defaults);
        if (parsed.Order is not { } order || parsed.Zone is not null) return null;
        var words = Synonyms.Tokenise(text);
        var bare = Synonyms.OrderPhrases.Any(p => p.Order == order && Synonyms.Tokenise(p.Phrase).SequenceEqual(words));
        return bare ? order : null;
    }
}

using IGL.Core.Config;
using IGL.Core.Voice;

namespace IGL.SpeechEval;

/// <summary>What the recogniser made of one clip.</summary>
public sealed record Row(Clip Clip, string Text, float Confidence, double LatencyMs, Balance Config)
{
    public const string None = "NONE";

    public string Expected => Clip.Nonsense ? None : Intent(CallParser.Parse(Clip.Phrase, 1f, Config));

    public string Parsed => Intent(CallParser.Parse(Text, Confidence, Config));

    public bool Correct => Expected == Parsed;

    /// <summary>The verdict if the confidence floor were different.</summary>
    public string ParsedAt(double floor) =>
        Confidence >= floor ? Intent(CallParser.Parse(Text, 1f, Config)) : None;

    public static string Intent(ParsedUtterance u)
    {
        if (u.Unrecognised) return None;
        var call = u.Zone is null ? null : $"CALL({u.Count?.ToString() ?? "-"},{u.Zone})";
        var order = u.Order is null ? null : $"ORDER({u.Order})";
        return string.Join('+', new[] { call, order }.Where(part => part is not null));
    }
}

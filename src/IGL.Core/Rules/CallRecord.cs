using IGL.Core.Arena;

namespace IGL.Core.Rules;

public sealed record CallRecord(int RevealId, double OnsetAt, double ReactionSec,
                                ZoneId? Said, int? CountSaid, CallVerdict Verdict, int Points)
{
    /// <summary>RevealId of a NoTarget call.</summary>
    public const int NoReveal = -1;
}

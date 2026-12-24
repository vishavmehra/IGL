using System.Collections.Generic;
using IGL.Core.Arena;

namespace IGL.Core.Rounds;

public sealed record RoundScript(int Index, IReadOnlyList<RevealEvent> Reveals,
                                 ZoneId HitSite, double HitAt, double EndAt, ulong Seed);

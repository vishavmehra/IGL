using System.Collections.Generic;
using IGL.Core.Arena;

namespace IGL.Core.Rules;

public sealed record FightInput(ZoneId HitSite, double HitAt, int Attackers, IReadOnlyList<double> DefenderArrivals,
                                double? CorrectOrderAt, int CorrectCalls, int RoundIndex,
                                double SkillEstimate, int MercyRerollsLeft, int Retakers = 0);

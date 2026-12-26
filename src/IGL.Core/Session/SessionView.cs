using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

/// <summary>Read-only projection for drawing. Never exposes live state objects.</summary>
public sealed record SessionView(
    double Now, Phase Phase, double? PhaseTimeLeft, int RoundIndex, bool KeyboardMode,
    double? HitIn, IReadOnlyList<RevealView> Reveals, IReadOnlyList<BotView> Bots,
    ScoreSheet Score, int LastDelta, ParsedUtterance? LastUtterance, CallVerdict? LastVerdict,
    IReadOnlyList<string> Hints, ResultSummary? Result)
{
    /// <summary>The practice step in Briefing; Done from RoundIntro on.</summary>
    public PracticeStep PracticeStep { get; init; }

    /// <summary>Seconds before the current step moves on by itself; null outside Briefing.</summary>
    public double? PracticeTimeLeft { get; init; }

    /// <summary>The player did the current step and its success is being shown.</summary>
    public bool PracticeCompleted { get; init; }

    /// <summary>The zone HINT_SAY_ZONE is about; null when that hint is not active.</summary>
    public ZoneId? HintZone { get; init; }

    /// <summary>The site HINT_GIVE_ORDER is about (A_SITE or B_SITE); null when that hint is not active.</summary>
    public ZoneId? HintSite { get; init; }
}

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
    IReadOnlyList<string> Hints, ResultSummary? Result);

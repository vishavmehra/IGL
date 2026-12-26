using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

/// <summary>Core to Shell. Immutable; At is session logic seconds.</summary>
public abstract record GameEvent(double At);

public sealed record PhaseChanged(double At, Phase From, Phase To) : GameEvent(At);
/// <summary>A practice step ended: done by the player, or timed out.</summary>
public sealed record PracticeStepDone(double At, PracticeStep Step, bool ByPlayer) : GameEvent(At);
public sealed record RevealShown(double At, RevealInstance Reveal) : GameEvent(At);
public sealed record RevealHidden(double At, int RevealId) : GameEvent(At);
public sealed record LastCallShown(double At) : GameEvent(At);
public sealed record UtteranceHeard(double At, ParsedUtterance Utterance) : GameEvent(At);
public sealed record CallScored(double At, CallRecord Record) : GameEvent(At);
public sealed record OrderAccepted(double At, OrderId Order, bool OnTime, string BotCallSign) : GameEvent(At);
public sealed record SquadPlanChanged(double At, IReadOnlyList<BotPlan> Plans) : GameEvent(At);
public sealed record FightResolved(double At, ZoneId Site, bool DefendersWon, double PWin, int Attackers) : GameEvent(At);
public sealed record RoundEnded(double At, int RoundIndex, bool Won, int RoundScore) : GameEvent(At);
public sealed record HintRequested(double At, string HintId) : GameEvent(At);
public sealed record VoiceLineRequested(double At, string LineId, string Speaker) : GameEvent(At);
public sealed record SessionResult(double At, ScoreSheet Score, string Title, CallRecord? BestCall) : GameEvent(At);
public sealed record LeaderboardUpdated(double At, int Rank, int Score) : GameEvent(At);
public sealed record ResetCompleted(double At) : GameEvent(At);

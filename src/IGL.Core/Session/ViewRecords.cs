using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

public sealed record RevealView(int Id, ZoneId Zone, int Count, bool Friendly, double TimeLeft);

public sealed record BotView(BotId Bot, ArenaPoint Position, ZoneId? Destination, OrderId? Order, BotActivity Activity);

public sealed record ResultSummary(int Total, string Title, int RoundsWon, int? FastestMs, int AccuracyPct,
                                   int? FasterThanPct, CallRecord? BestCall, int? Rank);

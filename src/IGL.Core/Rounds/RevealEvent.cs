using IGL.Core.Arena;

namespace IGL.Core.Rounds;

/// <summary>At and Window are seconds; At counts from the start of RoundLive.</summary>
public sealed record RevealEvent(double At, ZoneId Zone, int Count, bool Friendly, double Window);

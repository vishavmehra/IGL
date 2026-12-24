using IGL.Core.Arena;

namespace IGL.Core.Voice;

public sealed record ParsedUtterance(int? Count, ZoneId? Zone, OrderId? Order,
                                     string RawText, float Confidence, bool Unrecognised);

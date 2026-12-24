using IGL.Core.Arena;

namespace IGL.Core.Voice;

public sealed record ZonePhrase(string Phrase, ZoneId Zone);
public sealed record OrderPhrase(string Phrase, OrderId Order);

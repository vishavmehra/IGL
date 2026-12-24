using System;
using System.Collections.Generic;

namespace IGL.Core.Arena;

/// <summary>Authored silhouette positions, never random, so a reveal cannot sit on a zone boundary.</summary>
public static class RevealPoints
{
    public static IReadOnlyList<ArenaPoint> For(ZoneId zone) => throw new NotImplementedException();
}

using System;
using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;

namespace IGL.Core.Rounds;

public static class RoundGenerator
{
    public static RoundScript Generate(int index, DirectorParams p, IRng rng, ArenaGraph arena,
                                       IReadOnlyList<ZoneId> previousSites, Balance cfg) =>
        throw new NotImplementedException();
}

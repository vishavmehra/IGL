using System;
using System.Collections.Generic;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Leaderboard;

namespace IGL.Core.Session;

/// <summary>The phase machine and the only way time and input enter Core.</summary>
public sealed class SessionEngine
{
    public SessionEngine(Balance cfg, IRngFactory rng, ILeaderboardStore store, IDayProvider day, ulong seed = 0) =>
        throw new NotImplementedException();

    public IReadOnlyList<GameEvent> Tick(double dt, IReadOnlyList<InputEvent> inputs) =>
        throw new NotImplementedException();

    public SessionView Snapshot() => throw new NotImplementedException();

    public string GrammarJson() => throw new NotImplementedException();

    public void ForceReset(string reason) => throw new NotImplementedException();
}

using System;

namespace IGL.Core.Infra;

/// <summary>Local calendar date for leaderboard rollover. The Shell owns the system clock.</summary>
public interface IDayProvider
{
    DateOnly Today { get; }
}

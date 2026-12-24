using System;
using IGL.Core.Infra;

namespace IGL.Game.Boot;

/// <summary>Local date, so the daily board rolls over at the venue's midnight.</summary>
public sealed class SystemDayProvider : IDayProvider
{
    public DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
}

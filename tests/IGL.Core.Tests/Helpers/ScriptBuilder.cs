using IGL.Core.Arena;
using IGL.Core.Rounds;

namespace IGL.Core.Tests.Helpers;

public sealed class ScriptBuilder
{
    private readonly List<RevealEvent> _reveals = new();
    private ZoneId _site = ZoneId.A_SITE;
    private double _hitAt = 15;
    private int _index;

    public ScriptBuilder Round(int index)
    {
        _index = index;
        return this;
    }

    public ScriptBuilder Reveal(double at, ZoneId zone, int count = 1, bool friendly = false, double window = 1.6)
    {
        _reveals.Add(new RevealEvent(at, zone, count, friendly, window));
        return this;
    }

    public ScriptBuilder Hit(ZoneId site, double at)
    {
        _site = site;
        _hitAt = at;
        return this;
    }

    public RoundScript Build() => new(_index, _reveals.OrderBy(r => r.At).ToArray(), _site, _hitAt, _hitAt, 0);
}

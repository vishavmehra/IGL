using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Tests.Session;
using IGL.Core.Voice;

namespace IGL.Core.Tests.Contracts;

/// <summary>
/// Seeded noise for contract tests: every input type, stale and impossible stamps, broken frame times.
/// System.Random with a fixed seed is repeatable and keeps the engine's own generator out of the test.
/// </summary>
internal sealed class RandomPlayer(int seed)
{
    private static readonly double[] BadSteps =
        { 0, -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity };

    private static readonly string[] Phrases = Grammar.Phrases().ToArray();

    private readonly Random _random = new(seed);

    public double Step()
    {
        int roll = _random.Next(1000);
        if (roll < 30) return Pick(BadSteps);
        if (roll < 32) return 1e6;
        if (roll < 60) return 3 + _random.NextDouble() * 30;
        return 0.02 + _random.NextDouble() * 0.5;
    }

    public InputEvent[] Inputs(double now)
    {
        if (_random.Next(4) != 0) return Array.Empty<InputEvent>();
        return Enumerable.Range(0, 1 + _random.Next(3)).Select(_ => One(now)).ToArray();
    }

    private InputEvent One(double now)
    {
        double at = Stamp(now);
        return _random.Next(20) switch
        {
            0 or 1 or 2 => new ButtonPressed(at),
            3 => new ButtonReleased(at),
            4 => new SpeechOnset(at),
            >= 5 and <= 12 => new SpeechFinal(at, Stamp(now), Words(), Confidence()),
            13 or 14 => new KeyboardCall(at, Maybe(Zone()), Maybe(Count()), Maybe(Pick(Enum.GetValues<OrderId>()))),
            15 => new InitialsSubmitted(at, Pick(new[] { "", "AB", "zz9", "  ", "!!!", "ABCDEFGHIJ" })),
            16 or 17 => new CalibrationDone(at, Pick(new[] { -40f, 0f, float.NaN, float.NegativeInfinity })),
            // Staff keys stay rare, or no random session would ever get far.
            18 when _random.Next(10) == 0 => new StaffCommand(at, Pick(Enum.GetValues<StaffCommandId>())),
            _ => new ButtonPressed(at),
        };
    }

    private double Stamp(double now) => _random.Next(20) switch
    {
        0 => 0,
        1 => -1e9,
        2 => 1e9,
        3 => double.NaN,
        _ => now - _random.NextDouble() * 2,
    };

    private string Words() => _random.Next(3) switch
    {
        0 => Pick(Phrases),
        1 => Pick(new[] { "two ", "five ", "" }) + Rig.Words(Zone()) + Pick(new[] { "", " rotate a", " rotate b", " hold" }),
        _ => Pick(new[] { "rotate a", "rotate b", "hold", "push mid", "fall back", "", "[unk]", "banana" }),
    };

    private float Confidence() => Pick(new[] { 0.9f, 0.9f, 0.9f, 0.2f, 0f, -1f, float.NaN });

    private ZoneId Zone() => Pick(Enum.GetValues<ZoneId>());

    private int Count() => Pick(new[] { 0, 1, 2, 3, 5, -4, int.MaxValue });

    private T? Maybe<T>(T value) where T : struct => _random.Next(3) == 0 ? null : value;

    private T Pick<T>(IReadOnlyList<T> from) => from[_random.Next(from.Count)];
}

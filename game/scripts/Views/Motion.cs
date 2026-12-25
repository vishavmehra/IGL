using System;
using IGL.Game.Boot;

namespace IGL.Game.Views;

/// <summary>The one easing set. Screens animate with these and nothing else.</summary>
internal static class Motion
{
    private static bool? _reduced;

    public static bool Reduced => _reduced ??= Settings.Load().ReducedMotion;

    /// <summary>0 to 1 progress of a move that starts after delay and lasts duration seconds.</summary>
    public static float At(double time, double delay, double duration) =>
        (float)Math.Clamp((time - delay) / duration, 0, 1);

    public static float Out(float t) => 1 - ((1 - t) * (1 - t) * (1 - t));

    /// <summary>Ease-out with a small overshoot, for the one thing that lands.</summary>
    public static float Land(float t)
    {
        const float s = 1.6f;
        float u = t - 1;
        return 1 + (u * u * (((s + 1) * u) + s));
    }

    /// <summary>Vertical offset of something sliding up into place; fades only when motion is reduced.</summary>
    public static float Rise(float t, float distance = 40) => Reduced ? 0 : (1 - Out(t)) * distance;

    /// <summary>A number counting up to its value.</summary>
    public static int Roll(int value, double time, double duration = 1.2) =>
        (int)Math.Round(value * Out(At(time, 0, duration)));
}

using System;
using IGL.Core.Config;

namespace IGL.Core.Rules;

public static class Timing
{
    /// <summary>Floored so a guess made just before the flash cannot produce a zero or negative reaction.</summary>
    public static double Reaction(double onset, double shownAt, Balance cfg) =>
        Math.Max(onset - shownAt, cfg.MinReaction);

    /// <summary>Tolerates speech that starts slightly before the flash or shortly after it vanished.</summary>
    public static bool IsCallable(double onset, double shownAt, double window, Balance cfg) =>
        shownAt <= onset + cfg.EarlyOnsetTolerance && onset - (shownAt + window) <= cfg.LateCallGrace;

    public static int SpeedBonus(double reaction, Balance cfg)
    {
        double share = 1 - (reaction - cfg.SpeedFloor) / (cfg.SpeedCeiling - cfg.SpeedFloor);
        return (int)Math.Round(cfg.SpeedBonusMax * Math.Clamp(share, 0, 1), MidpointRounding.AwayFromZero);
    }
}

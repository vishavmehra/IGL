#if DEBUG
using IGL.Game.Dev;

namespace IGL.Voice.Tests;

public class BoothFrameStatsTests
{
    [Fact]
    public void Percentile_is_the_nearest_rank_within_one_step()
    {
        var stats = new FrameStats();
        for (int i = 1; i <= 100; i++)
        {
            stats.Add(i);
        }

        Assert.Equal(99, stats.Percentile(0.99), 0.06);   // one step, plus rounding
        Assert.Equal(50, stats.Percentile(0.5), 0.06);
        Assert.Equal(100, stats.Worst);
        Assert.Equal(50.5, stats.Average, 6);
    }

    [Fact]
    public void A_very_long_frame_is_kept_as_the_worst_and_clearing_empties()
    {
        var stats = new FrameStats();
        stats.Add(900);
        Assert.Equal(900, stats.Worst);
        stats.Clear();
        Assert.Equal((0, 0.0, 0.0), (stats.Count, stats.Worst, stats.Percentile(0.99)));
    }
}
#endif

using IGL.Game.Speech.Signal;

/// <summary>AT-04's rule, as the dev player applies it.</summary>
public class MoveVerdictTests
{
    [Theory]
    [InlineData(-700, 0, MoveVerdict.Passed)]      // fast path: moved before the release
    [InlineData(1000, 0, MoveVerdict.Passed)]
    [InlineData(1001, 0, MoveVerdict.Failed)]
    [InlineData(1400, 500, MoveVerdict.NotMeasurable)]
    [InlineData(2500, 500, MoveVerdict.Failed)]    // late even without the stall
    public void Judge(double moveMs, double stalledMs, MoveVerdict expected) =>
        Assert.Equal(expected, VoiceLatency.Judge(moveMs, stalledMs));
}

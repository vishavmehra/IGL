using IGL.Game.Speech.Signal;

namespace IGL.Voice.Tests;

public class ProjectTests
{
    [Fact]
    public void Speech_runs_at_the_rate_the_model_was_trained_on() => Assert.Equal(16000, Levels.SampleRate);
}

using IGL.Core.Session;

namespace IGL.Core.Tests.Session;

/// <summary>"Faster than X%" compares voices only: a key press is not a shout (design-doc.md 453-457).</summary>
public sealed class KeyboardReactionPoolTests
{
    [Fact]
    public void Commit_VoicePlay_AddsItsReactionToTheDaysPool()
    {
        var rig = new Rig();

        PlayOne(rig, keyboard: false);

        Assert.Single(Samples(rig));
    }

    [Fact]
    public void Commit_KeyboardPlay_AddsNoReactionButStillCountsThePlay()
    {
        var rig = new Rig();

        PlayOne(rig, keyboard: true);

        Assert.Empty(Samples(rig));
        Assert.Equal(1, rig.Store.Data.DailyHistory.Single().Plays);
    }

    [Fact]
    public void Result_KeyboardPlay_IsNotComparedWithVoicePlayers()
    {
        var rig = new Rig();
        PlayOne(rig, keyboard: false);

        ResultSummary result = PlayOne(rig, keyboard: true);

        Assert.NotNull(result.FastestMs);
        Assert.Null(result.FasterThanPct);
        Assert.Single(Samples(rig));
    }

    [Fact]
    public void Result_VoicePlayAfterAVoicePlay_IsCompared()
    {
        var rig = new Rig();
        PlayOne(rig, keyboard: false);

        Assert.NotNull(PlayOne(rig, keyboard: false).FasterThanPct);
    }

    private static List<int> Samples(Rig rig) => rig.Store.Data.DailyHistory.Single().ReactionsMs;

    /// <summary>One whole session with a single correct call; returns what the result screen showed.</summary>
    private static ResultSummary PlayOne(Rig rig, bool keyboard)
    {
        if (rig.View.KeyboardMode != keyboard)
        {
            rig.Staff(StaffCommandId.ToggleKeyboardMode);
        }

        rig.DriveTo(Phase.RoundLive);
        var zone = rig.NextReveal().Reveal.Source.Zone;
        if (keyboard)
        {
            rig.Send(new KeyboardCall(rig.Now, zone, null, null));
        }
        else
        {
            rig.Say(Rig.Words(zone));
        }

        rig.RunUntil(Phase.Initials);
        ResultSummary result = rig.View.Result!;
        rig.Send(new InitialsSubmitted(rig.Now, "ABC"));
        rig.RunUntil(Phase.Attract);
        return result;
    }
}

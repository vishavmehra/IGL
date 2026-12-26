using IGL.Core.Config;
using IGL.Core.Rounds;

namespace IGL.Core.Tests.Config;

public class BalanceTests
{
    private readonly Balance _cfg = new();

    [Fact]
    public void Session_and_round_numbers_match_balance_doc()
    {
        Assert.Equal(new[] { 2.0, 7.5, 2.5, 2.0, 5.5, 9.0, 20.0, 4.0, 45.0, 150.0 }, new[]
        {
            _cfg.CalibrateSeconds, _cfg.PracticeCallSeconds, _cfg.RoundIntroSeconds, _cfg.RoundResolveSeconds,
            _cfg.ResultSeconds, _cfg.ReplayMaxSeconds, _cfg.InitialsTimeoutSeconds, _cfg.LeaderboardShowSeconds,
            _cfg.WalkAwaySeconds, _cfg.MaxSessionSeconds,
        });
        Assert.Equal(0.75, _cfg.RoundThreeWindowFactor);
        Assert.Equal((5.5, 1.0), (_cfg.PracticeOrderSeconds, _cfg.PracticeBeatSeconds));
        Assert.Equal((60, 2.0), (_cfg.PtsPushMid, _cfg.PushMidGrace));
        Assert.Equal(new[] { 3.0, 1.0 }, new[] { _cfg.ReplayMinSeconds, _cfg.ReplayTailSeconds });
        Assert.Equal(new[] { 3, 2.5, 1.6, 0.8, 4.0, 2.2, 8.5, 10.0, 26, 3, 1.0, 1.0, 3, 2, 2 }, new[]
        {
            _cfg.RoundCount, _cfg.FirstRevealAt, _cfg.RevealWindowMax, _cfg.RevealWindowMin, _cfg.GapMax,
            _cfg.GapMin, _cfg.HitDelayAfterLastRevealMin, _cfg.HitDelayAfterLastRevealMax, _cfg.RoundMaxSeconds,
            _cfg.FakeFromRound, _cfg.FakePMin, _cfg.FakePMax, _cfg.MaxSilhouettesPerReveal,
            _cfg.Round2MinGroup, _cfg.SameSiteMaxStreak,
        });
    }

    [Fact]
    public void Voice_and_scoring_numbers_match_balance_doc()
    {
        Assert.Equal(new[] { 20, 12, 3, 40, 0.55, 0.15, 1.2, 0.05, 4, 5, 2 }, new[]
        {
            _cfg.VadFrameMs, _cfg.VadMarginDb, _cfg.VadConsecutiveFrames, _cfg.PttIgnoreMs, _cfg.MinConfidence,
            _cfg.EarlyOnsetTolerance, _cfg.LateCallGrace, _cfg.MinReaction, _cfg.SpamCount, _cfg.SpamWindow,
            _cfg.SpamLockout,
        });
        Assert.Equal(new[] { 100, 40, -50, -75, 50, -10, 150, 0.40, 3.00, 200, 80, -100, 120, 200, 25, 100 }, new[]
        {
            _cfg.PtsZoneCorrect, _cfg.PtsZoneAdjacent, _cfg.PtsZoneWrong, _cfg.PtsFriendlyFire,
            _cfg.PtsCountCorrect, _cfg.PtsCountWrong, _cfg.SpeedBonusMax, _cfg.SpeedFloor, _cfg.SpeedCeiling,
            _cfg.PtsOrderOnTime, _cfg.PtsOrderLate, _cfg.PtsOrderWrong, _cfg.PtsReadFake, _cfg.PtsRoundWin,
            _cfg.StreakStep, _cfg.StreakCap,
        });
    }

    [Fact]
    public void Fight_director_and_board_numbers_match_balance_doc()
    {
        Assert.Equal(new[] { 5.0, 2.5, 0.15, 0.45, 0.18, 0.15, 1.5, 0.20, 0.50, 0.03, 0.09, 0.05, 0.95, 0.85, 1, 0.30 }, new[]
        {
            _cfg.RotationSeconds, _cfg.PushMidSeconds, _cfg.OrderReactSeconds, _cfg.FightBase, _cfg.FightPerBodyDiff,
            _cfg.FightSetupBonus, _cfg.SetupLeadSeconds, _cfg.FightLatePenalty, _cfg.FightRetakePenalty, _cfg.FightInfoPerCall,
            _cfg.FightInfoCap, _cfg.PWinMin, _cfg.PWinMax, _cfg.RoundOnePWinFloor, _cfg.MercyRerolls,
            _cfg.MercySkillThreshold,
        });
        Assert.Equal(new[] { 0.30, 1.6, 0.5, 1.8, 0.6, 0.5, 0.4, 0.1, 10, 500, 7 }, new[]
        {
            _cfg.EmaAlpha, _cfg.EmaReactionStart, _cfg.EmaAccuracyStart, _cfg.ReactionSkillSlow,
            _cfg.ReactionSkillFast, _cfg.SkillWeightReaction, _cfg.SkillWeightAccuracy, _cfg.SkillWeightOrders,
            _cfg.DisplayTopN, _cfg.DailySamplesCap, _cfg.HistoryDays,
        });
        Assert.Equal("C9F", _cfg.SkipInitialsPrefix);
    }

    [Fact]
    public void Rotation_is_possible_and_reveal_tables_cover_every_round()
    {
        Assert.True(_cfg.HitDelayAfterLastRevealMin >= _cfg.RotationSeconds + 3.5);
        Assert.Equal(_cfg.RoundCount, _cfg.PathRevealsPerRound.Count);
        Assert.Equal(_cfg.RoundCount, _cfg.LurkersPerRound.Count);
    }

    [Fact]
    public void Director_starts_just_below_the_mercy_threshold()
    {
        double start = DirectorState.Initial(_cfg).SkillEstimate;
        Assert.Equal(0.5 * (0.2 / 1.2) + 0.4 * 0.5, start, 9);
        Assert.True(start < _cfg.MercySkillThreshold);
    }

    [Fact]
    public void Every_string_id_has_text_and_placeholders_format()
    {
        Assert.All(Strings.Ids, id => Assert.False(string.IsNullOrWhiteSpace(Strings.Get(id))));
        Assert.Equal(35, VoiceLines.All.Count);
        Assert.Equal("Fastest call: 620 ms", Strings.Format(Strings.UiResultFastest, ("ms", "620")));
    }
}

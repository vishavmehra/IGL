using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>Every tunable number. Mirrors docs/balance.md section 1; passed around as cfg.</summary>
public sealed class Balance
{
    // Session and phases (seconds)
    public double CalibrateSeconds { get; init; } = 2.0;
    public double CalibrateTimeoutSeconds { get; init; } = 2.5;   // flow.md: cap if CalibrationDone never arrives
    public double PracticeCallSeconds { get; init; } = 7.5;       // first contact: read, find the button
    public double PracticeOrderSeconds { get; init; } = 5.5;    // 6.0 overran the 150 s contract
    public double PracticeStepSeconds => (PracticeCallSeconds + PracticeOrderSeconds) / 2;   // Shell only: twice this is Briefing
    public double PracticeBeatSeconds { get; init; } = 1.0;       // shown success; counts inside the step
    public double RoundIntroSeconds { get; init; } = 2.5;
    public double RoundResolveSeconds { get; init; } = 2.0;
    public double ResultSeconds { get; init; } = 5.5;
    public double ResultMinSeconds { get; init; } = 1.0;          // a press meant for round 3 must not skip the score
    public double ReplayMaxSeconds { get; init; } = 9.0;
    public double ReplayMinSeconds { get; init; } = 3.0;          // long enough to read the replay title
    public double ReplayTailSeconds { get; init; } = 1.0;         // a breath after the clip ends
    public double InitialsTimeoutSeconds { get; init; } = 20.0;
    public double LeaderboardShowSeconds { get; init; } = 4.0;
    public double ResetSeconds { get; init; } = 1.0;              // flow.md
    public double WalkAwaySeconds { get; init; } = 45.0;
    public double MaxSessionSeconds { get; init; } = 150;

    // Rounds and reveals
    public int RoundCount { get; init; } = 3;
    public double FirstRevealAt { get; init; } = 2.5;
    public double RevealWindowMax { get; init; } = 1.6;
    public double RevealWindowMin { get; init; } = 0.8;
    public double RoundThreeWindowFactor { get; init; } = 0.75;   // share of the window's room above the minimum
    public double GapMax { get; init; } = 4.0;
    public double GapMin { get; init; } = 2.2;
    public double HitDelayAfterLastRevealMin { get; init; } = 8.5;
    public double HitDelayAfterLastRevealMax { get; init; } = 10.0;
    public double RoundMaxSeconds { get; init; } = 26;
    public int FakeFromRound { get; init; } = 3;                  // 1-based
    public double FakePMin { get; init; } = 1.0;               // owner: round 3 always has its fake
    public double FakePMax { get; init; } = 1.0;
    public int MaxSilhouettesPerReveal { get; init; } = 3;
    public int Round2MinGroup { get; init; } = 2;                 // one push reveal in round 2 is at least this big
    public int SameSiteMaxStreak { get; init; } = 2;
    public IReadOnlyList<int> PathRevealsPerRound { get; init; } = new[] { 2, 2, 2 };
    public IReadOnlyList<int> LurkersPerRound { get; init; } = new[] { 0, 1, 0 };

    // Voice and timing
    public int VadFrameMs { get; init; } = 20;
    public double VadMarginDb { get; init; } = 12;
    public int VadConsecutiveFrames { get; init; } = 3;
    public int PttIgnoreMs { get; init; } = 40;
    public double VadLoudMarginDb { get; init; } = 18;            // margin above CalibrationLoudFloorDb
    public double NoOnsetSeconds { get; init; } = 0.10;           // assumed onset for a quiet talker
    public double VoiceTailSeconds { get; init; } = 0.12;         // keep listening so the last word is not cut
    public double FastPathStableSeconds { get; init; } = 0.30;     // false partials held 0.21-0.23 s
    public double WorkerStallSeconds { get; init; } = 2.0;
    public double ClipFraction { get; init; } = 0.01;
    public double ReplayBufferSeconds { get; init; } = 90;
    public double MinConfidence { get; init; } = 0.55;
    public double EarlyOnsetTolerance { get; init; } = 0.15;
    public double LateCallGrace { get; init; } = 1.2;
    public double MinReaction { get; init; } = 0.05;
    public int SpamCount { get; init; } = 4;
    public double SpamWindow { get; init; } = 5;
    public double SpamLockout { get; init; } = 2;
    public double CalibrationLoudFloorDb { get; init; } = -20;    // flow.md

    // Scoring
    public int PtsZoneCorrect { get; init; } = 100;
    public int PtsZoneAdjacent { get; init; } = 40;
    public int PtsZoneWrong { get; init; } = -50;
    public int PtsFriendlyFire { get; init; } = -75;
    public int PtsCountCorrect { get; init; } = 50;
    public int PtsCountWrong { get; init; } = -10;
    public int SpeedBonusMax { get; init; } = 150;
    public double SpeedFloor { get; init; } = 0.40;
    public double SpeedCeiling { get; init; } = 3.00;
    public int PtsOrderOnTime { get; init; } = 200;
    public int PtsOrderLate { get; init; } = 80;
    public int PtsOrderWrong { get; init; } = -100;
    public int PtsReadFake { get; init; } = 120;
    public double ReadFakeGrace { get; init; } = 1.0;             // technical-doc 5.3
    public int PtsPushMid { get; init; } = 60;                    // half of PtsReadFake
    public double PushMidGrace { get; init; } = 2.0;
    public int PtsRoundWin { get; init; } = 200;
    public int StreakStep { get; init; } = 25;
    public int StreakCap { get; init; } = 100;

    // Squad and fights
    public double RotationSeconds { get; init; } = 5.0;
    public double PushMidSeconds { get; init; } = 2.5;
    public double OrderReactSeconds { get; init; } = 0.15;
    public double FightBase { get; init; } = 0.45;
    public double FightPerBodyDiff { get; init; } = 0.18;
    public double FightSetupBonus { get; init; } = 0.15;
    public double SetupLeadSeconds { get; init; } = 1.5;
    public double FightLatePenalty { get; init; } = 0.20;         // subtracted from pWin
    public double FightRetakePenalty { get; init; } = 0.50;       // FALL_BACK: subtracted from pWin
    public double FightInfoPerCall { get; init; } = 0.03;
    public double FightInfoCap { get; init; } = 0.09;
    public double PWinMin { get; init; } = 0.05;
    public double PWinMax { get; init; } = 0.95;
    public double RoundOnePWinFloor { get; init; } = 0.85;
    public int MercyRerolls { get; init; } = 1;
    public double MercySkillThreshold { get; init; } = 0.30;   // just above the 0.283 start skill
    public int MinAttackers { get; init; } = 2;                   // technical-doc 5.5

    // Director
    public double EmaAlpha { get; init; } = 0.30;
    public double EmaReactionStart { get; init; } = 1.6;
    public double EmaAccuracyStart { get; init; } = 0.5;
    public double ReactionSkillSlow { get; init; } = 1.8;
    public double ReactionSkillFast { get; init; } = 0.6;
    public double SkillWeightReaction { get; init; } = 0.5;
    public double SkillWeightAccuracy { get; init; } = 0.4;
    public double SkillWeightOrders { get; init; } = 0.1;

    // Leaderboard
    public int DisplayTopN { get; init; } = 10;
    public int DailySamplesCap { get; init; } = 500;
    public int HistoryDays { get; init; } = 7;
    public string SkipInitialsPrefix { get; init; } = "C9F";
    public int InitialsLength { get; init; } = 3;

    // Title bands: minimum score (content.md 3.5)
    public int TitleRookieMin { get; init; } = 800;
    public int TitleShotcallerMin { get; init; } = 1500;
    public int TitleStratMin { get; init; } = 2300;
    public int TitleProMin { get; init; } = 3000;
    public int TitleCaptainMin { get; init; } = 3600;

    // Hints, voice and staff timings (content.md)
    public double HintGiveOrderLead { get; init; } = 8.0;          // latest moment before the hit
    public int HintHoldButtonHits { get; init; } = 2;
    public double HintHoldButtonWindow { get; init; } = 5.0;
    public double ClutchMarginSeconds { get; init; } = 1.0;
    public double SayAgainCooldown { get; init; } = 4.0;
    public double StaffConfirmSeconds { get; init; } = 3.0;
}

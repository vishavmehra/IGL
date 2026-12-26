using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Core.Session;

/// <summary>Everything a session can change. Reset replaces the whole object, so new fields reset for free.</summary>
public sealed class SessionState
{
    public const int CurrentSchema = 1;

    public int SchemaVersion = CurrentSchema;
    public ulong Seed;
    public IRng Rng;
    public bool KeyboardMode;                 // staff setting: the only value carried across a reset

    public Phase Phase = Phase.Attract;
    public double Now;                        // logic seconds since reset
    public double TimeInPhase;
    public double SessionStartedAt;           // when Attract was left, for MaxSessionSeconds
    public double LastInputTime;              // walk-away detection
    public bool KeyboardCallAccepted;         // a typed score stays on the keyboard board
    public bool ButtonHeld;
    public double? PendingOnset;
    public float NoiseFloorDb;
    public bool CalibrationRestarted;

    public PracticeStep PracticeStep;         // meaningful in Briefing; Done afterwards
    public bool PracticeCompleted;            // the player did the current step; its beat is running
    public double PracticeStepStartedAt;      // TimeInPhase
    public double PracticeDoneAt;             // TimeInPhase
    public double PracticeEndedAt;            // speech that began before this never counts in a round

    public int RoundIndex;                    // 0..RoundCount-1
    public RoundScript? CurrentRound;
    public double RoundStartedAt;             // logic time RoundLive began
    public int NextRevealIndex;
    public int NextRevealId;
    public List<RevealInstance> Reveals = new();   // all shown this round; hidden ones stay for late-call grace
    public List<ZoneId> SiteHistory = new();
    public OrderId? RoundOrder;               // order in effect this round
    public double RoundOrderAt;               // when it was first given
    public bool ReadFakeAwarded;
    public bool PushMidAwarded;
    public bool FightDone;
    public int CorrectCallsThisRound;
    public int RoundStartTotal;

    public SquadState Squad = new();
    public ScoreSheet Score = new();
    public DirectorState Director;
    public List<CallRecord> Calls = new();
    public SpamGuardState Spam = new();
    public int MercyRerollsLeft;

    public HashSet<string> ShownHints = new(); // membership tests only; never iterate
    public bool CountEverSpoken;
    public bool OrderEverGiven;
    public int VoiceLineCursor;               // round-robin speaker rotation
    public double? LastSayAgainAt;

    public HashSet<int> HiddenRevealIds = new(); // RevealHidden already sent; never iterate
    public ZoneId? HintZone;                     // what the round 1 "say the zone" hint names
    public double HintZoneUntil;                 // its reveal can no longer be called after this
    public int HintRevealId = -1;                // last reveal that hint was raised for
    public List<double> OpenMicOnsets = new();   // speech heard with the button up, for the hold hint
    public List<string> ActiveHints = new();
    public int LastDelta;
    public ParsedUtterance? LastUtterance;
    public CallVerdict? LastVerdict;
    public ResultSummary? Result;
    public double? ReplayLength;                 // set once the Shell reports the end of the clip
    public Phase? ResetFrom;                     // ForceReset happened; the next Tick reports it

    public SessionState(Balance cfg, ulong seed, IRng rng, bool keyboardMode = false)
    {
        Seed = seed;
        Rng = rng;
        KeyboardMode = keyboardMode;
        Director = DirectorState.Initial(cfg);
        MercyRerollsLeft = cfg.MercyRerolls;
    }
}

using System.Collections.Generic;
using System.Globalization;
using IGL.Core.Arena;

namespace IGL.Core.Config;

/// <summary>Screen text and hints (content.md 3.1, 3.2).</summary>
public static partial class Strings
{
    public const string UiAttractPrompt = "UI_ATTRACT_PROMPT";
    public const string UiAttractTag = "UI_ATTRACT_TAG";
    public const string UiAttractBest = "UI_ATTRACT_BEST";
    // Not shown until it is true: the docs require the credit to be accurate before it is on screen.
    // public const string UiAttractCredit = "UI_ATTRACT_CREDIT";
    public const string UiCalibrate = "UI_CALIBRATE";
    public const string UiCalibrateLoud = "UI_CALIBRATE_LOUD";
    public const string UiBriefPtt = "UI_BRIEF_PTT";
    public const string UiRound1 = "UI_ROUND_1";
    public const string UiRound2 = "UI_ROUND_2";
    public const string UiRound3 = "UI_ROUND_3";
    public const string UiRoundWon = "UI_ROUND_WON";
    public const string UiRoundLost = "UI_ROUND_LOST";
    public const string UiSayAgain = "UI_SAY_AGAIN";
    public const string UiSpam = "UI_SPAM";
    public const string UiHeardOk = "UI_HEARD_OK";
    public const string UiHeardBad = "UI_HEARD_BAD";
    public const string UiResultScore = "UI_RESULT_SCORE";
    public const string UiResultFastest = "UI_RESULT_FASTEST";
    public const string UiResultAccuracy = "UI_RESULT_ACCURACY";
    public const string UiResultPercentile = "UI_RESULT_PERCENTILE";
    public const string UiReplayTitle = "UI_REPLAY_TITLE";
    public const string UiInitialsPrompt = "UI_INITIALS_PROMPT";
    public const string UiInitialsHelp = "UI_INITIALS_HELP";
    public const string UiBoardTitle = "UI_BOARD_TITLE";
    public const string UiBoardNow = "UI_BOARD_NOW";
    public const string UiBoardKeyboard = "UI_BOARD_KEYBOARD";
    public const string UiKeyboardBanner = "UI_KEYBOARD_BANNER";
    public const string HintSayZone = "HINT_SAY_ZONE";
    public const string HintHoldButton = "HINT_HOLD_BUTTON";
    public const string HintGiveOrder = "HINT_GIVE_ORDER";
    public const string HintCounts = "HINT_COUNTS";
    public const string HintFake = "HINT_FAKE";

    // Coaching that names the zone or site (see Coach); the practice lines inside Briefing.
    public const string HintSayZoneNamed = "HINT_SAY_ZONE_NAMED";
    public const string HintSayZoneNamedKeys = "HINT_SAY_ZONE_NAMED_KEYS";
    public const string HintGiveOrderNamed = "HINT_GIVE_ORDER_NAMED";
    public const string HintGiveOrderNamedKeys = "HINT_GIVE_ORDER_NAMED_KEYS";
    public const string UiPracticeCall = "UI_PRACTICE_CALL";
    public const string UiPracticeCallKeys = "UI_PRACTICE_CALL_KEYS";
    public const string UiPracticeOrder = "UI_PRACTICE_ORDER";
    public const string UiPracticeOrderKeys = "UI_PRACTICE_ORDER_KEYS";

    /// <summary>
    /// A hint's text, naming SessionView.HintZone or HintSite when it is about one. Keys follow the
    /// keyboard map: zones 1-9 in ZoneId order, Q rotates A, W rotates B.
    /// </summary>
    public static string Coach(string hintId, bool keyboard, ZoneId? zone, ZoneId? site)
    {
        if (hintId == HintSayZone && zone is ZoneId z)
        {
            return Format(keyboard ? HintSayZoneNamedKeys : HintSayZoneNamed,
                ("zone", Get("ZONE_" + z)), ("key", ((int)z + 1).ToString(CultureInfo.InvariantCulture)));
        }

        if (hintId == HintGiveOrder && site is ZoneId s)
        {
            bool a = s == ZoneId.A_SITE;
            return Format(keyboard ? HintGiveOrderNamedKeys : HintGiveOrderNamed,
                ("site", a ? "A" : "B"), ("key", a ? "Q" : "W"));
        }

        return Get(keyboard ? ForKeyboard(hintId) : hintId);
    }

    public const string UiAttractPromptKeys = "UI_ATTRACT_PROMPT_KEYS";

    public const string HintSayZoneKeys = "HINT_SAY_ZONE_KEYS";

    public const string HintGiveOrderKeys = "HINT_GIVE_ORDER_KEYS";

    public const string HintCountsKeys = "HINT_COUNTS_KEYS";





    public const string UiKeysZones = "UI_KEYS_ZONES";

    public const string UiKeysCounts = "UI_KEYS_COUNTS";

    public const string UiKeysOrders1 = "UI_KEYS_ORDERS_1";

    public const string UiKeysOrders2 = "UI_KEYS_ORDERS_2";

    /// <summary>The keyboard wording of a hint, or the ID itself when it reads the same either way.</summary>
    public static string ForKeyboard(string id) => id switch
    {
        HintSayZone => HintSayZoneKeys,
        HintGiveOrder => HintGiveOrderKeys,
        HintCounts => HintCountsKeys,
        _ => id,
    };

    public const string UiInitialsHelpSave = "UI_INITIALS_HELP_SAVE";

    public const string UiInitialsHelpSaveKeys = "UI_INITIALS_HELP_SAVE_KEYS";

    public const string UiInitialsHelpWait = "UI_INITIALS_HELP_WAIT";

    public const string UiRoundPoints = "UI_ROUND_POINTS";
    public const string UiAttractGoal = "UI_ATTRACT_GOAL";
    public const string UiPracticeTag = "UI_PRACTICE_TAG";
    public const string UiPracticeWhySee = "UI_PRACTICE_WHY_SEE";
    public const string UiPracticeWhyTell = "UI_PRACTICE_WHY_TELL";
    public const string UiPracticeWhyOrder = "UI_PRACTICE_WHY_ORDER";
    public const string UiPracticeHold = "UI_PRACTICE_HOLD";
    public const string UiPracticeMarked = "UI_PRACTICE_MARKED";
    public const string UiPracticeMoving = "UI_PRACTICE_MOVING";
    public const string UiPracticeDone = "UI_PRACTICE_DONE";
    public const string UiPracticeHeard = "UI_PRACTICE_HEARD";
    public const string UiPopupReadFake = "UI_POPUP_READ_FAKE";
    public const string UiPopupPushMid = "UI_POPUP_PUSH_MID";

    public const string UiMapFallback = "UI_MAP_FALLBACK";

    public const string UiReplayNoCall = "UI_REPLAY_NO_CALL";

    private static void AddScreen(Dictionary<string, string> table)
    {
        foreach (var (id, text) in new Dictionary<string, string>
        {
            [UiAttractPrompt] = "HOLD THE BUTTON AND CALL IT",
            [UiAttractTag] = "BE THE IGL",
            [UiAttractBest] = "TODAY'S BEST: {score} — {initials}",
            // [UiAttractCredit] = "Built with JetBrains Rider", // not true yet, see the constant above
            [UiCalibrate] = "Stay quiet — tuning to the room…",
            [UiCalibrateLoud] = "Loud here! Keep the mic close to your mouth",
            [UiBriefPtt] = "Hold the button while you talk",
            [UiRound1] = "ROUND 1 — WARM-UP",
            [UiRound2] = "ROUND 2 — READ",
            [UiRound3] = "ROUND 3 — CLUTCH",
            [UiRoundWon] = "ROUND WON",
            [UiRoundLost] = "ROUND LOST",
            [UiSayAgain] = "Say again?",
            [UiSpam] = "One call at a time",
            [UiHeardOk] = "{phrase} ✓",
            [UiHeardBad] = "{phrase} ✗",
            [UiResultScore] = "SCORE",
            [UiResultFastest] = "Fastest call: {ms} ms",
            [UiResultAccuracy] = "Accuracy: {pct}%",
            [UiResultPercentile] = "Faster than {pct}% of today's players",
            [UiReplayTitle] = "YOUR BEST CALL",
            [UiInitialsPrompt] = "ENTER YOUR INITIALS",
            [UiInitialsHelp] = "Type, or Up/Down · Left/Right to move · Enter: save · Esc: skip",
            [UiBoardTitle] = "TODAY'S TOP IGLS",
            [UiBoardNow] = "NOW PLAYING — ROUND {n}",
            [UiBoardKeyboard] = "KEYBOARD MODE",
            [UiKeyboardBanner] = "KEYBOARD MODE — 1-9 zones · Q-T orders",
            [HintSayZone] = "Say where they are: \"A LONG\"",
            [HintHoldButton] = "Hold the button while you talk",
            [HintGiveOrder] = "Tell them where to go: \"ROTATE A\"",
            [HintCounts] = "Say how many: \"TWO B MAIN\"",
            [HintFake] = "Blue = your team. Don't call them!",
            [HintSayZoneNamed] = "SAY: {zone}",
            [HintSayZoneNamedKeys] = "PRESS {key} FOR {zone}",
            [HintGiveOrderNamed] = "THEY'RE ATTACKING {site}. SAY: ROTATE {site}",
            [HintGiveOrderNamedKeys] = "THEY'RE ATTACKING {site}. PRESS {key}",
            [UiPracticeCall] = "SAY: A LONG",
            [UiPracticeCallKeys] = "PRESS 1 FOR A LONG",
            [UiPracticeOrder] = "NOW SAY: ROTATE A",
            [UiPracticeOrderKeys] = "NOW PRESS Q: ROTATE A",
            [UiAttractPromptKeys] = "PRESS SPACE TO START",
            [HintSayZoneKeys] = "Press the zone number: 1 is A LONG",
            [HintGiveOrderKeys] = "Send your squad: press Q for ROTATE A",
            [HintCountsKeys] = "2 enemies: Shift+number · 3: Ctrl+number",
            [UiKeysZones] = "1-9: call that zone",
            [UiKeysCounts] = "Shift = 2 enemies · Ctrl = 3",
            [UiKeysOrders1] = "Q rotate A · W rotate B · E hold",
            [UiKeysOrders2] = "R push mid · T fall back",
            [UiInitialsHelpSave] = "Button: hold to change the letter, tap to confirm",
            [UiInitialsHelpSaveKeys] = "Space: hold to change the letter, tap to confirm",
            [UiInitialsHelpWait] = "When time runs out, typed letters are saved",
            [UiRoundPoints] = "Points earned: {points}",
            [UiAttractGoal] = "Red enemies attack A or B. Call them out and send your squad.",
            [UiPracticeTag] = "PRACTICE",
            [UiPracticeWhySee] = "Red = enemy. Your squad can't see them.",
            [UiPracticeWhyTell] = "Tell them where.",
            [UiPracticeWhyOrder] = "They're attacking A. Send your squad!",
            [UiPracticeHold] = "HOLD THE BUTTON AND",
            [UiPracticeMarked] = "ENEMY MARKED!",
            [UiPracticeMoving] = "SQUAD ON THE WAY!",
            [UiPracticeDone] = "That's it. Now for real!",
            [UiPracticeHeard] = "We heard: {words}",
            [UiPopupReadFake] = "READ THE FAKE",
            [UiPopupPushMid] = "GOOD PUSH",
            [UiMapFallback] = "FALL BACK SPOT",
            [UiReplayNoCall] = "Next time, call what you see!",
        })
        {
            table.Add(id, text);
        }
    }
}

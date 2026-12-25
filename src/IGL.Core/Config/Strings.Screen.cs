using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>Screen text and hints (content.md 3.1, 3.2).</summary>
public static partial class Strings
{
    public const string UiAttractPrompt = "UI_ATTRACT_PROMPT";
    public const string UiAttractTag = "UI_ATTRACT_TAG";
    public const string UiAttractBest = "UI_ATTRACT_BEST";
    public const string UiAttractCredit = "UI_ATTRACT_CREDIT";
    public const string UiCalibrate = "UI_CALIBRATE";
    public const string UiCalibrateLoud = "UI_CALIBRATE_LOUD";
    public const string UiBriefTitle = "UI_BRIEF_TITLE";
    public const string UiBriefLine = "UI_BRIEF_LINE";
    public const string UiBriefEx1 = "UI_BRIEF_EX1";
    public const string UiBriefEx2 = "UI_BRIEF_EX2";
    public const string UiBriefEx3 = "UI_BRIEF_EX3";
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

    public const string UiAttractPromptKeys = "UI_ATTRACT_PROMPT_KEYS";

    private static void AddScreen(Dictionary<string, string> table)
    {
        foreach (var (id, text) in new Dictionary<string, string>
        {
            [UiAttractPrompt] = "HOLD THE BUTTON AND CALL IT",
            [UiAttractTag] = "BE THE IGL",
            [UiAttractBest] = "TODAY'S BEST: {score} — {initials}",
            [UiAttractCredit] = "Built with JetBrains Rider",
            [UiCalibrate] = "Stay quiet — tuning to the room…",
            [UiCalibrateLoud] = "Loud here! Keep the mic close to your mouth",
            [UiBriefTitle] = "YOU ARE THE IGL",
            [UiBriefLine] = "Spot enemies. Call where they are. Send your squad.",
            [UiBriefEx1] = "\"TWO B MAIN\"",
            [UiBriefEx2] = "\"ROTATE A\"",
            [UiBriefEx3] = "\"HOLD\"",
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
            [UiInitialsHelp] = "Up/Down to change · Button for next · Wait to skip",
            [UiBoardTitle] = "TODAY'S TOP IGLS",
            [UiBoardNow] = "NOW PLAYING — ROUND {n}",
            [UiBoardKeyboard] = "KEYBOARD MODE",
            [UiKeyboardBanner] = "KEYBOARD MODE — 1-9 zones · Q-T orders",
            [HintSayZone] = "Say where they are: \"A LONG\"",
            [HintHoldButton] = "Hold the button while you talk",
            [HintGiveOrder] = "Tell them where to go: \"ROTATE A\"",
            [HintCounts] = "Say how many: \"TWO B MAIN\"",
            [HintFake] = "Blue = your team. Don't call them!",
            [UiAttractPromptKeys] = "PRESS SPACE TO START",
        })
        {
            table.Add(id, text);
        }
    }
}

using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>Briefing sub-labels (content.md 6), microphone words for the player and the staff mic test.</summary>
public static partial class Strings
{
    public const string UiBriefSub1 = "UI_BRIEF_SUB1";
    public const string UiBriefSub2 = "UI_BRIEF_SUB2";
    public const string UiBriefSub3 = "UI_BRIEF_SUB3";
    public const string UiInitialsHelpPad = "UI_INITIALS_HELP_PAD";
    public const string UiBoardAllTime = "UI_BOARD_ALL_TIME";
    public const string UiResultRounds = "UI_RESULT_ROUNDS";
    public const string UiResultCalls = "UI_RESULT_CALLS";
    public const string UiResultOrders = "UI_RESULT_ORDERS";
    public const string UiResultRoundWins = "UI_RESULT_ROUND_WINS";
    public const string UiLastCall = "UI_LAST_CALL";
    public const string StaffQuitAgain = "STAFF_QUIT_AGAIN";
    public const string StaffRemoved = "STAFF_REMOVED";
    public const string StaffNothingToRemove = "STAFF_NOTHING_TO_REMOVE";
    public const string UiMicClipping = "UI_MIC_CLIPPING";
    public const string UiMicHearing = "UI_MIC_HEARING";
    public const string MicTitle = "MIC_TITLE";
    public const string MicNoneListed = "MIC_NONE_LISTED";
    public const string MicNotListed = "MIC_NOT_LISTED";
    public const string MicPosition = "MIC_POSITION";
    public const string MicNoneFound = "MIC_NONE_FOUND";
    public const string MicCheckPlug = "MIC_CHECK_PLUG";
    public const string MicKeys = "MIC_KEYS";
    public const string MicLevel = "MIC_LEVEL";
    public const string MicRoom = "MIC_ROOM";
    public const string MicSpeechAbove = "MIC_SPEECH_ABOVE";
    public const string MicDecibels = "MIC_DECIBELS";
    public const string MicSilent = "MIC_SILENT";
    public const string MicLastHeard = "MIC_LAST_HEARD";
    public const string MicNothingYet = "MIC_NOTHING_YET";
    public const string MicNoneInMode = "MIC_NONE_IN_MODE";
    public const string MicWaiting = "MIC_WAITING";
    public const string MicRoomLoud = "MIC_ROOM_LOUD";
    public const string MicClippingStaff = "MIC_CLIPPING_STAFF";
    public const string MicWorking = "MIC_WORKING";
    public const string MicCheckThen = "MIC_CHECK_THEN";
    public const string MicThenKey = "MIC_THEN_KEY";
    public const string MicHoldAndSay = "MIC_HOLD_AND_SAY";
    public const string MicSample = "MIC_SAMPLE";

    private static void AddUi(Dictionary<string, string> table)
    {
        foreach (var (id, text) in new Dictionary<string, string>
        {
            [UiBriefSub1] = "where + how many",
            [UiBriefSub2] = "send the squad",
            [UiBriefSub3] = "stay put",
            [UiInitialsHelpPad] = "Pad: D-pad or stick to change · Start saves · Back skips",
            [UiBoardAllTime] = "ALL-TIME BEST",
            [UiResultRounds] = "ROUNDS",
            [UiResultCalls] = "CALL POINTS",
            [UiResultOrders] = "ORDER POINTS",
            [UiResultRoundWins] = "WIN POINTS",
            [UiLastCall] = "LAST CALL",
            [StaffQuitAgain] = "Press Q again to quit",
            [StaffRemoved] = "Last leaderboard entry removed",
            [StaffNothingToRemove] = "No leaderboard entry to remove",
            [UiMicClipping] = "Too loud: move the mic away a little",
            [UiMicHearing] = "HEARING YOU",
            [MicTitle] = "MIC TEST",
            [MicNoneListed] = "No microphone listed",
            [MicNotListed] = "Microphone (not in the list of {n})",
            [MicPosition] = "Microphone {i} of {n}",
            [MicNoneFound] = "No microphone found",
            [MicCheckPlug] = "Check the headset plug",
            [MicKeys] = "Ctrl+Shift+ D next mic · M close",
            [MicLevel] = "Level now: {db}",
            [MicRoom] = "room {db}",
            [MicSpeechAbove] = "speech above {db}",
            [MicDecibels] = "{n} dB",
            [MicSilent] = "silent",
            [MicLastHeard] = "Last heard",
            [MicNothingYet] = "nothing yet",
            [MicNoneInMode] = "No microphone in this mode",
            [MicWaiting] = "Waiting for audio",
            [MicRoomLoud] = "Room too loud: mic close to the mouth",
            [MicClippingStaff] = "Clipping: move the mic away a little",
            [MicWorking] = "Mic is working",
            [MicCheckThen] = "Check the headset plug,",
            [MicThenKey] = "then Ctrl+Shift+D",
            [MicHoldAndSay] = "Hold the button and say:",
            [MicSample] = "two b main",
        })
        {
            table.Add(id, text);
        }
    }
}

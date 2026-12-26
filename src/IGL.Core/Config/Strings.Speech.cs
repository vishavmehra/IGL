using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>What the player sees while voice starts, and what staff read when it fails.</summary>
public static partial class Strings
{
    public const string UiAttractLoading = "UI_ATTRACT_LOADING";
    public const string StaffSpeechSlow = "STAFF_SPEECH_SLOW";
    public const string StaffSpeechFailed = "STAFF_SPEECH_FAILED";
    public const string StaffSpeechStalled = "STAFF_SPEECH_STALLED";
    public const string StaffSpeechNotStarted = "STAFF_SPEECH_NOT_STARTED";
    public const string StaffSpeechNoLibrary = "STAFF_SPEECH_NO_LIBRARY";
    public const string StaffSpeechNoLoad = "STAFF_SPEECH_NO_LOAD";
    public const string StaffSpeechFailing = "STAFF_SPEECH_FAILING";
    public const string StaffModelUnreadable = "STAFF_MODEL_UNREADABLE";
    public const string StaffNoRecogniser = "STAFF_NO_RECOGNISER";
    public const string StaffVoskChanged = "STAFF_VOSK_CHANGED";
    public const string StaffMicLost = "STAFF_MIC_LOST";
    public const string StaffMicNone = "STAFF_MIC_NONE";
    public const string StaffMicNoFrames = "STAFF_MIC_NO_FRAMES";
    public const string StaffMicSilent = "STAFF_MIC_SILENT";
    public const string UiMicOffDeaf = "UI_MIC_OFF_DEAF";
    public const string UiMicOffGone = "UI_MIC_OFF_GONE";
    public const string UiMicOffSlow = "UI_MIC_OFF_SLOW";
    public const string UiMicOffBroken = "UI_MIC_OFF_BROKEN";
    public const string UiMicKeys = "UI_MIC_KEYS";
    public const string UiMicBack = "UI_MIC_BACK";
    public const string UiMicNoSound = "UI_MIC_NO_SOUND";
    public const string UiMicWhyDeaf = "UI_MIC_WHY_DEAF";
    public const string UiMicWhyGone = "UI_MIC_WHY_GONE";
    public const string UiMicWhySlow = "UI_MIC_WHY_SLOW";
    public const string UiMicWhyBroken = "UI_MIC_WHY_BROKEN";

    private static void AddSpeech(Dictionary<string, string> table)
    {
        foreach (var (id, text) in new Dictionary<string, string>
        {
            [UiAttractLoading] = "Getting ready...",
            [UiMicOffDeaf] = "CAN'T HEAR YOUR MICROPHONE",
            [UiMicOffGone] = "NO MICROPHONE FOUND",
            [UiMicOffSlow] = "VOICE IS NOT READY YET",
            [UiMicOffBroken] = "VOICE IS NOT WORKING",
            [UiMicKeys] = "Playing with the keyboard: 1-9 = zones, Q-T = orders",
            [UiMicBack] = "MICROPHONE IS BACK",
            [UiMicNoSound] = "No sound from the microphone",
            [UiMicWhyDeaf] = "No sound from the microphone. Check it, or play with the keyboard.",
            [UiMicWhyGone] = "No microphone found. Plug it in, or play with the keyboard.",
            [UiMicWhySlow] = "Voice is still getting ready. You can play with the keyboard.",
            [UiMicWhyBroken] = "Voice is not working. Tell the staff, or play with the keyboard.",
            [StaffSpeechSlow] = "Speech is still loading. Keyboard mode is on until it is ready.",
            [StaffSpeechFailed] = "Speech recognition failed. Restart the game.",
            [StaffSpeechStalled] = "The speech engine keeps freezing.",
            [StaffSpeechNotStarted] = "Speech could not start: {what} ({error})",
            [StaffSpeechNoLibrary] = "a speech library is missing",
            [StaffSpeechNoLoad] = "the speech model did not load",
            [StaffSpeechFailing] = "The speech engine keeps failing ({error})",
            [StaffModelUnreadable] = "Vosk could not load a speech model from '{path}'. Is the model folder there and complete?",
            [StaffNoRecogniser] = "Vosk could not create a recogniser for this grammar.",
            [StaffVoskChanged] = "The Vosk package changed: no native handle to check.",
            [StaffMicLost] = "Voice is off: no microphone was found. Plug it in.",
            [StaffMicNone] = "No microphone found. Plug in the headset. On a Mac, also allow the microphone in System Settings.",
            [StaffMicNoFrames] = "No audio from the microphone. Check the cable or pick it again. On a Mac, also check the microphone permission.",
            [StaffMicSilent] = "Microphone is silent. Check mute, the chosen device and the system microphone permission.",
        })
        {
            table.Add(id, text);
        }
    }
}

using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>Voice-line table (content.md 3.3, 3.4). Text is both the spoken line and the caption.</summary>
public static class VoiceLines
{
    public const string Commander = "Commander";

    public static IReadOnlyList<VoiceLine> All { get; } = new VoiceLine[]
    {
        new("VL_CALL_OK_NOVA", "Nova", VoiceEvent.CallCorrect, "Got eyes!"),
        new("VL_CALL_OK_ROOK", "Rook", VoiceEvent.CallCorrect, "Copy that."),
        new("VL_CALL_OK_ECHO", "Echo", VoiceEvent.CallCorrect, "That's an easy read."),
        new("VL_CALL_OK_VALE", "Vale", VoiceEvent.CallCorrect, "Noted."),
        new("VL_CALL_COUNT_ROOK", "Rook", VoiceEvent.CallCount2, "Copy, you called two."),
        new("VL_CALL_COUNT3_NOVA", "Nova", VoiceEvent.CallCount3, "Copy, you called three!"),
        new("VL_CALL_CLOSE_ECHO", "Echo", VoiceEvent.CallAdjacent, "Close enough!"),
        new("VL_CALL_WRONG_VALE", "Vale", VoiceEvent.CallWrong, "I don't see them there."),
        new("VL_CALL_WRONG_NOVA", "Nova", VoiceEvent.CallWrong, "Nothing here!"),
        new("VL_FRIENDLY_ROOK", "Rook", VoiceEvent.FriendlyFire, "That's me!"),
        new("VL_FRIENDLY_ECHO", "Echo", VoiceEvent.FriendlyFire, "Hey, I'm on your team!"),
        new("VL_ROTATE_A_NOVA", "Nova", VoiceEvent.RotateA, "Rotating A!"),
        new("VL_ROTATE_A_ROOK", "Rook", VoiceEvent.RotateA, "Moving to A."),
        new("VL_ROTATE_B_ECHO", "Echo", VoiceEvent.RotateB, "Rotating B!"),
        new("VL_ROTATE_B_VALE", "Vale", VoiceEvent.RotateB, "On my way to B."),
        new("VL_HOLD_ROOK", "Rook", VoiceEvent.Hold, "Holding."),
        new("VL_HOLD_VALE", "Vale", VoiceEvent.Hold, "I'm staying put."),
        new("VL_PUSH_MID_ECHO", "Echo", VoiceEvent.PushMid, "Taking mid!"),
        new("VL_PUSH_MID_NOVA", "Nova", VoiceEvent.PushMid, "Pushing mid!"),
        new("VL_FALLBACK_ROOK", "Rook", VoiceEvent.FallBack, "Falling back — retake!"),
        new("VL_LATE_VALE", "Vale", VoiceEvent.LateOrder, "Bit late… going!"),
        new("VL_READ_FAKE_ECHO", "Echo", VoiceEvent.ReadFake, "Good read, they're faking."),
        new("VL_SAY_AGAIN_ROOK", "Rook", VoiceEvent.SayAgain, "Say again?"),
        new("VL_WIN_NOVA", "Nova", VoiceEvent.RoundWon, "Round's ours!"),
        new("VL_WIN_ECHO", "Echo", VoiceEvent.RoundWon, "Too easy!"),
        new("VL_LOSE_VALE", "Vale", VoiceEvent.RoundLost, "We'll get the next one."),
        new("VL_LOSE_ROOK", "Rook", VoiceEvent.RoundLost, "Regroup."),
        new("VL_CLUTCH_NOVA", "Nova", VoiceEvent.Clutch, "Clutch call!"),
        new("VL_SESSION_END_ROOK", "Rook", VoiceEvent.SessionEnd, "Great comms, captain."),
        new("VC_TWO_A_LONG", Commander, VoiceEvent.Attract, "Two A long!"),
        new("VC_ROTATE_A", Commander, VoiceEvent.Attract, "Rotate A!"),
        new("VC_ONE_MID", Commander, VoiceEvent.Attract, "One mid."),
        new("VC_ROTATE_B", Commander, VoiceEvent.Attract, "Rotate B, rotate B!"),
        new("VC_HOLD", Commander, VoiceEvent.Attract, "Hold… hold."),
        new("VC_THREE_VENT", Commander, VoiceEvent.Attract, "Three vent!"),
    };
}

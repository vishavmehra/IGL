using System.Collections.Generic;

namespace IGL.Core.Config;

/// <summary>Titles, zone names and staff text (content.md 3.5-3.7).</summary>
public static partial class Strings
{
    public const string TitleRecruit = "TITLE_RECRUIT";
    public const string TitleRookie = "TITLE_ROOKIE";
    public const string TitleShotcaller = "TITLE_SHOTCALLER";
    public const string TitleStrat = "TITLE_STRAT";
    public const string TitlePro = "TITLE_PRO";
    public const string TitleCaptain = "TITLE_CAPTAIN";
    public const string ZoneALong = "ZONE_A_LONG";
    public const string ZoneAShort = "ZONE_A_SHORT";
    public const string ZoneASite = "ZONE_A_SITE";
    public const string ZoneMid = "ZONE_MID";
    public const string ZoneTower = "ZONE_TOWER";
    public const string ZoneGarden = "ZONE_GARDEN";
    public const string ZoneBMain = "ZONE_B_MAIN";
    public const string ZoneBSite = "ZONE_B_SITE";
    public const string ZoneVent = "ZONE_VENT";
    public const string StaffTitle = "STAFF_TITLE";
    public const string StaffMicMissing = "STAFF_MIC_MISSING";
    public const string StaffModelMissing = "STAFF_MODEL_MISSING";
    public const string StaffConfirmClear = "STAFF_CONFIRM_CLEAR";
    public const string StaffMicOk = "STAFF_MIC_OK";
    public const string StaffListKey = "STAFF_LIST_KEY";
    public const string StaffBoardNotSaved = "STAFF_BOARD_NOT_SAVED";
    public const string StaffBoardFallback = "STAFF_BOARD_FALLBACK";

    private static void AddNames(Dictionary<string, string> table)
    {
        foreach (var (id, text) in new Dictionary<string, string>
        {
            [TitleRecruit] = "FRESH RECRUIT",
            [TitleRookie] = "ROOKIE IGL",
            [TitleShotcaller] = "SHOTCALLER",
            [TitleStrat] = "STRAT GENIUS",
            [TitlePro] = "PRO COMMS",
            [TitleCaptain] = "SKY CAPTAIN",
            [ZoneALong] = "A LONG",
            [ZoneAShort] = "A SHORT",
            [ZoneASite] = "A SITE",
            [ZoneMid] = "MID",
            [ZoneTower] = "TOWER",
            [ZoneGarden] = "GARDEN",
            [ZoneBMain] = "B MAIN",
            [ZoneBSite] = "B SITE",
            [ZoneVent] = "VENT",
            [StaffTitle] = "STAFF — Ctrl+Shift+ R reset · L clear board (press twice) · I remove last entry · M mic test · D next mic · K keyboard · S board screen · Q quit (press twice) · F11 fullscreen (no Ctrl+Shift)",
            [StaffMicMissing] = "No microphone found — keyboard mode is on",
            [StaffModelMissing] = "Speech model missing — run tools/fetch_model and restart",
            [StaffConfirmClear] = "Clear today's leaderboard? Press L again within 3 s",
            [StaffMicOk] = "Mic OK — level {db} dBFS, floor {floor} dBFS",
            [StaffListKey] = "M show or hide this list",
            [StaffBoardNotSaved] = "Leaderboard NOT saved: {error}",
            [StaffBoardFallback] = "Old leaderboard is locked or damaged; saving to {file}",
        })
        {
            table.Add(id, text);
        }
    }
}

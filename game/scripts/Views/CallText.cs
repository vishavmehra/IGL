using System.Linq;
using Godot;
using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Game.Views;

/// <summary>How a scored call reads on screen.</summary>
internal static class CallText
{
    public static string Phrase(CallRecord call)
    {
        string zone = call.Said is { } said ? Strings.Get("ZONE_" + said) : "";
        return call.CountSaid is { } count ? count + " " + zone : zone;
    }
}

/// <summary>A spoken line on screen: the speaker's name in their own colour, then the words.</summary>
internal static class Caption
{
    public static bool IsTeammate(string lineId) => Speaker(lineId) != VoiceLines.Commander;

    public static float Width(string lineId) =>
        ScreenKit.Measure(ScreenKit.Heavy, Name(lineId), 44) + 14 + ScreenKit.Measure(ScreenKit.Bold, Strings.Get(lineId), ScreenKit.Body);

    public static void Draw(CanvasItem canvas, string lineId, float x, float y, float maxWidth)
    {
        string name = Name(lineId);
        float lead = ScreenKit.Measure(ScreenKit.Heavy, name, 44) + 14;
        ScreenKit.Over(canvas, name, x, y, 44, Colour(Speaker(lineId)), font: ScreenKit.Heavy);
        ScreenKit.Over(canvas, Strings.Get(lineId), x + lead, y, ScreenKit.Body, Palette.CloudWhite, maxWidth - lead);
    }

    private static string Speaker(string lineId) => VoiceLines.All.First(l => l.Id == lineId).Speaker;

    private static string Name(string lineId) => Speaker(lineId).ToUpperInvariant() + ":";

    // Four cool tints: all clearly "your side", still told apart. The name itself carries the meaning.
    private static Color Colour(string speaker) => speaker switch
    {
        "Rook" => new Color("b5d8ff"),
        "Echo" => new Color("4fd8e0"),
        "Vale" => new Color("a9a4ff"),
        _ => Palette.SkyBlue,
    };
}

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

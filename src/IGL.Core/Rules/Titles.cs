using IGL.Core.Config;

namespace IGL.Core.Rules;

public static class Titles
{
    public static string IdFor(int score, Balance cfg) =>
        score >= cfg.TitleCaptainMin ? Strings.TitleCaptain
        : score >= cfg.TitleProMin ? Strings.TitlePro
        : score >= cfg.TitleStratMin ? Strings.TitleStrat
        : score >= cfg.TitleShotcallerMin ? Strings.TitleShotcaller
        : score >= cfg.TitleRookieMin ? Strings.TitleRookie
        : Strings.TitleRecruit;

    public static string TextFor(int score, Balance cfg) => Strings.Get(IdFor(score, cfg));
}

using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using IGL.Core.Config;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;

namespace IGL.Core.Tests.Golden;

/// <summary>
/// One event per line, every field written by hand: reflection order is not guaranteed and record
/// ToString follows the current culture, so neither is safe to compare across machines.
/// </summary>
internal static class GoldenFormat
{
    public static string Line(GameEvent e) => (Num(e.At) + " " + e.GetType().Name + " " + Fields(e)).TrimEnd();

    private static string Fields(GameEvent e) => e switch
    {
        PhaseChanged p => $"{p.From} -> {p.To}",
        RevealShown r => $"id={Int(r.Reveal.Id)} zone={r.Reveal.Source.Zone} count={Int(r.Reveal.Source.Count)}"
                         + $" friendly={Flag(r.Reveal.Source.Friendly)} window={Num(r.Reveal.Source.Window)}"
                         + $" shownAt={Num(r.Reveal.ShownAt)}",
        RevealHidden r => $"id={Int(r.RevealId)}",
        UtteranceHeard u => $"text='{u.Utterance.RawText}' count={Opt(u.Utterance.Count)} zone={Opt(u.Utterance.Zone)}"
                            + $" order={Opt(u.Utterance.Order)} conf={Num(u.Utterance.Confidence)}"
                            + $" unrecognised={Flag(u.Utterance.Unrecognised)}",
        CallScored c => Call(c.Record),
        OrderAccepted o => $"order={o.Order} onTime={Flag(o.OnTime)} bot={o.BotCallSign}",
        SquadPlanChanged s => string.Join(" | ", s.Plans.Select(Plan)),
        FightResolved f => $"site={f.Site} defendersWon={Flag(f.DefendersWon)} pWin={Num(f.PWin)}",
        RoundEnded r => $"round={Int(r.RoundIndex)} won={Flag(r.Won)} score={Int(r.RoundScore)}",
        HintRequested h => $"hint={h.HintId}",
        VoiceLineRequested v => $"line={v.LineId} speaker={v.Speaker}",
        SessionResult s => $"title='{s.Title}' {Sheet(s.Score)} best=[{(s.BestCall is null ? "-" : Call(s.BestCall))}]",
        LeaderboardUpdated l => $"rank={Int(l.Rank)} score={Int(l.Score)}",
        PracticeStepDone p => $"step={p.Step} byPlayer={Flag(p.ByPlayer)}",
        LastCallShown => "",
        ResetCompleted => "",
        _ => throw new NotSupportedException($"Golden log has no format for {e.GetType().Name}; add one."),
    };

    /// <summary>Changes when any tunable changes, so a stale golden says why instead of just differing.</summary>
    public static string BalanceHash(Balance cfg)
    {
        var text = new StringBuilder();
        foreach (PropertyInfo p in typeof(Balance).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                     .OrderBy(p => p.Name, StringComparer.Ordinal))
        {
            object value = p.GetValue(cfg)!;
            text.Append(p.Name).Append('=')
                .Append(value is IEnumerable<int> list
                    ? string.Join(",", list.Select(Int))
                    : Convert.ToString(value, CultureInfo.InvariantCulture))
                .Append('\n');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    private static string Call(CallRecord r) =>
        $"reveal={Int(r.RevealId)} onset={Num(r.OnsetAt)} reaction={Num(r.ReactionSec)} said={Opt(r.Said)}"
        + $" count={Opt(r.CountSaid)} verdict={r.Verdict} points={Int(r.Points)}";

    private static string Plan(BotPlan p) =>
        $"{p.Bot} to={Opt(p.Destination)} order={p.Order} depart={Num(p.DepartAt)} arrive={Num(p.ArriveAt)}"
        + $" path={string.Join(">", p.Path.Select(a => $"({Num(a.X)},{Num(a.Y)})"))}";

    private static string Sheet(ScoreSheet s) =>
        $"total={Int(s.Total)} calls={Int(s.CallPoints)} orders={Int(s.OrderPoints)} rounds={Int(s.RoundPoints)}"
        + $" streak={Int(s.Streak)} roundsWon={Int(s.RoundsWon)} correct={Int(s.CallsCorrect)}/{Int(s.CallsTotal)}"
        + $" fastest={(s.FastestReaction == double.MaxValue ? "-" : Num(s.FastestReaction))}";

    // Adding zero turns -0.0 into 0.0, which would otherwise print as "-0".
    private static string Num(double value) =>
        (Math.Round(value, 4, MidpointRounding.AwayFromZero) + 0.0).ToString("0.####", CultureInfo.InvariantCulture);

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "yes" : "no";

    private static string Opt<T>(T? value) where T : struct =>
        value is T v ? Convert.ToString(v, CultureInfo.InvariantCulture)! : "-";
}

using System.Linq;
using IGL.Core.Config;
using IGL.Core.Rules;

namespace IGL.Core.Session;

public sealed partial class SessionEngine
{
    private void HintOnce(string id, TickEvents events)
    {
        if (_state.ShownHints.Add(id))
        {
            ShowHint(id, events.All);
        }
    }

    // Runs last so a button press or order in this same tick suppresses the hint.
    private void RunHints(TickEvents events)
    {
        SessionState s = _state;
        if (!SpamGuard.IsLockedOut(s.Spam, s.Now))
        {
            s.ActiveHints.Remove(Strings.UiSpam);
        }

        if (s.Phase is Phase.RoundIntro or Phase.RoundLive
            && !s.KeyboardMode && s.OpenMicOnsets.Count >= _cfg.HintHoldButtonHits)
        {
            HintOnce(Strings.HintHoldButton, events);
        }

        if (s.Phase != Phase.RoundLive || s.RoundIndex != 0 || s.FightDone)
        {
            return;
        }

        // Round 1 coaching: every enemy until the first correct call, then where to send the squad.
        if (s.CorrectCallsThisRound == 0 && s.Reveals.LastOrDefault(r => !r.Source.Friendly) is { } seen
            && s.Now > seen.ShownAt && seen.Id != s.HintRevealId)   // once it has been on screen
        {
            s.HintRevealId = seen.Id;
            s.HintZone = seen.Source.Zone;
            s.HintZoneUntil = seen.HiddenAt + _cfg.LateCallGrace;
            ShowHint(Strings.HintSayZone, events.All);
        }

        if (s.CorrectCallsThisRound > 0 || s.Now >= s.HintZoneUntil)
        {
            s.ActiveHints.Remove(Strings.HintSayZone);
        }

        bool allShown = s.NextRevealIndex == s.CurrentRound!.Reveals.Count && s.Reveals.Count > 0;
        if (!s.OrderEverGiven && allShown
            && (s.Reveals[^1].HiddenAt <= s.Now || s.Now >= HitAt - _cfg.HintGiveOrderLead))
        {
            HintOnce(Strings.HintGiveOrder, events);
        }
    }
}

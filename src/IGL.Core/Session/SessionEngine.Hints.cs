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

        if (s.Calls.Count == 0 && s.Reveals.Count > 0)
        {
            double shownAt = s.Reveals[0].ShownAt;
            bool pressed = s.ButtonHeld || s.LastButtonPressAt >= shownAt;
            if (!pressed && s.Now - shownAt >= _cfg.HintSayZoneDelay)
            {
                HintOnce(Strings.HintSayZone, events);
            }
        }

        if (!s.OrderEverGiven && s.Now >= HitAt - _cfg.HintGiveOrderLead)
        {
            HintOnce(Strings.HintGiveOrder, events);
        }
    }
}

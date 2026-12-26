#if DEBUG
using System;
using System.Linq;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Voice;

namespace IGL.Game.Dev;

/// <summary>What the automatic player does with a live round, by key or by voice.</summary>
public sealed partial class AutoPlayer
{
    private PracticeStep? _practised;

    // Each step once, after a moment to read it. A walking player leaves it to time out.
    private void Practise(SessionView view, string persona)
    {
        if (persona == "walk" || view.PracticeCompleted || _practised == view.PracticeStep || _inPhase < 1.5)
        {
            return;
        }

        _practised = view.PracticeStep;
        if (persona == "silent")
        {
            Press(1);   // presses and says nothing, as in a round
        }
        else if (view.PracticeStep == PracticeStep.Order)
        {
            After(0.8, () => Order(OrderId.ROTATE_A));
        }
        else if (persona == "mixed")
        {
            // A wrong place first, so the retry is seen.
            Call(ZoneId.B_MAIN, 1);
            After(2.5, () => Call(ZoneId.A_LONG, 1));
        }
        else
        {
            Call(ZoneId.A_LONG, 1);
        }
    }

    private void Play(SessionView view, string persona)
    {
        if (persona == "walk")
        {
            return;
        }

        // Silent players press the button without speaking, which keeps them from counting as gone.
        if (persona == "silent")
        {
            if (_clock >= _nextPress)
            {
                Press(20);
            }

            return;
        }

        foreach (var reveal in view.Reveals)
        {
            if (!_seen.Add(reveal.Id))
            {
                continue;
            }

            var n = _reveals++;
            var r = reveal;
            After(0.35 + (0.1 * n), () => Answer(r, n, persona));
        }

        if (persona == "mixed" && view.RoundIndex == 2 && !_ordered && view.HitIn is < 3)
        {
            _ordered = true;
            Order(OrderId.ROTATE_A);   // deliberately late
        }
    }

    private void Answer(RevealView r, int n, string persona)
    {
        var count = Math.Min(r.Count, 3);
        if (r.Friendly)
        {
            if (persona == "good")
            {
                Order(OrderId.HOLD);
            }
            else
            {
                Call(r.Zone, count);
            }

            return;
        }

        var zone = r.Zone;
        if (persona == "mixed" && n == 1)
        {
            zone = _host.Arena.Neighbours(r.Zone)[0];
        }
        else if (persona == "mixed" && n == 2)
        {
            zone = Enum.GetValues<ZoneId>().First(z => z != r.Zone && !_host.Arena.AreAdjacent(z, r.Zone));
        }

        Call(zone, count);

        var site = _host.Arena.ApproachZones(ZoneId.A_SITE).Contains(r.Zone) ? OrderId.ROTATE_A
            : _host.Arena.ApproachZones(ZoneId.B_SITE).Contains(r.Zone) ? OrderId.ROTATE_B
            : (OrderId?)null;
        if (site is { } order && !_ordered && (persona == "good" || _view!.RoundIndex == 0))
        {
            _ordered = true;
            After(0.5, () => Order(order));
        }

        if (persona == "mixed" && _view!.RoundIndex == 1 && n == 0)
        {
            After(0.8, () => Order(OrderId.PUSH_MID));
            After(3.0, () => Order(OrderId.FALL_BACK));
            After(5.0, () => Say("banana"));
            for (var i = 0; i < 6; i++)
            {
                After(9.0 + (0.15 * i), () => Call(ZoneId.TOWER, 1));
            }
        }
    }

    public void Call(ZoneId zone, int count)
    {
        if (_view is not { Phase: Phase.RoundLive or Phase.Briefing })
        {
            return;
        }

        if (!_options.Voice || _view.KeyboardMode)
        {
            _keys.Tap(Key.Key1 + (int)zone, shift: count == 2, ctrl: count >= 3);
            return;
        }

        var words = count switch { 2 => "two ", 3 => "three ", _ => "" };
        Say(words + Synonyms.ZonePhrases.First(p => p.Zone == zone).Phrase);
    }

    public void Order(OrderId order)
    {
        if (_view is not { Phase: Phase.RoundLive or Phase.Briefing })
        {
            return;
        }

        if (!_options.Voice || _view.KeyboardMode)
        {
            Key[] keys = { Key.Q, Key.W, Key.E, Key.R, Key.T };
            _keys.Tap(keys[(int)order]);
            return;
        }

        Say(Synonyms.OrderPhrases.First(p => p.Order == order).Phrase);
    }

    private void Say(string text)
    {
        if (_feed is not null)
        {
            _toSay.Enqueue(text);   // one clip at a time, as one mouth does
            return;
        }

        if (!Stressing)
        {
            _keys.Tap(Key.Space, ticks: 8);   // under stress it is already held
        }

        After(0.05, () =>
        {
            _host.Send(at => new SpeechOnset(at));
            _host.Send(at => new SpeechFinal(at, at, text, 1f));
        });
    }
}
#endif

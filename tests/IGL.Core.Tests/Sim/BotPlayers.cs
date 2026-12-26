using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Infra;
using IGL.Core.Rounds;
using IGL.Core.Session;
using IGL.Core.Tests.Session;

namespace IGL.Core.Tests.Sim;

/// <summary>
/// A simulated player. It learns only from the events and the countdown a real player is shown, and acts
/// only through input events; the round script never reaches it.
/// </summary>
internal sealed class BotPlayer
{
    private const double KeepAliveEvery = 10;       // the silent bot must not trip walk-away
    private static readonly ZoneId[] Zones = Enum.GetValues<ZoneId>();

    private readonly BotProfile _bot;
    private readonly IRng _rng;
    private readonly ArenaGraph _arena = new();
    private readonly List<(double Due, Action<double> Act)> _plans = new();
    private readonly List<InputEvent> _outbox = new();

    private Phase _phase = Phase.Attract;
    private int _round = -1;
    private int _skippedRound;
    private int _seenA, _seenB;
    private ZoneId? _latestSite, _orderedSite;
    private bool _early, _late;
    private double _nextKeepAlive = KeepAliveEvery, _nextSpam;

    public BotPlayer(BotProfile bot, IRng rng)
    {
        _bot = bot;
        _rng = rng;
        _skippedRound = rng.Next(3);
    }

    /// <summary>Inputs for the tick about to run. hitIn is asked for only when the bot is watching it.</summary>
    public IReadOnlyList<InputEvent> Act(double now, Func<double?> hitIn)
    {
        _outbox.Clear();
        if (now == 0)
        {
            Tap(now);
        }

        if (!_bot.Speaks && now >= _nextKeepAlive)
        {
            _nextKeepAlive = now + KeepAliveEvery;
            _outbox.Add(new ButtonReleased(now));
        }

        if (_bot.SpamPeriod is double period && _phase == Phase.RoundLive && now >= _nextSpam)
        {
            _nextSpam = now + period;
            Say(_bot.SpamSays ?? Rig.Words(Zones[_rng.Next(Zones.Length)]), now);
        }

        if (_late && _phase == Phase.RoundLive && Believed() is ZoneId site
            && hitIn() is double left && left <= _bot.LateOrderAtHitIn)
        {
            _late = false;
            Say(Rotate(site), now);
        }

        // Added order is kept among plans that fall due together.
        for (int i = 0; i < _plans.Count; i++)
        {
            var (due, act) = _plans[i];
            if (due <= now)
            {
                _plans.RemoveAt(i--);
                act(now);
            }
        }

        return _outbox;
    }

    public void See(GameEvent e)
    {
        switch (e)
        {
            case PhaseChanged change:
                _phase = change.To;
                if (change.To == Phase.Calibrate)
                {
                    _plans.Add((change.At + new Balance().CalibrateSeconds,
                                now => _outbox.Add(new CalibrationDone(now, -40))));
                }
                else if (change.To == Phase.Briefing && _bot.Speaks)
                {
                    // The practice call, at a newcomer's pace; a silent bot lets it time out.
                    _plans.Add((change.At + 2, now => Say("a long", now)));
                    _plans.Add((change.At + 4, now => Say("rotate a", now)));
                }
                else if (change.To == Phase.RoundIntro)
                {
                    StartRound();
                }
                else if (change.To == Phase.RoundLive && _bot.Chant is string chant)
                {
                    _plans.Add((change.At + 1, now => Say(chant, now)));
                }
                else if (change.To == Phase.RoundResolve)
                {
                    _plans.Clear();
                }

                break;
            case RevealShown shown when _bot.Speaks && _bot.SpamPeriod is null:
                Watch(shown);
                break;
        }
    }

    private void StartRound()
    {
        _round++;
        _plans.Clear();
        _seenA = _seenB = 0;
        _latestSite = _orderedSite = null;
        _early = _bot.Orders switch
        {
            OrderHabit.Every => true,
            OrderHabit.FirstRoundOnly => _round == 0,
            OrderHabit.TwoOfThree => _round != _skippedRound,
            _ => false,
        };
        _late = false;
        if (_bot.LateRate > 0 && (!_early || _bot.FirstOrderCanBeLate) && _rng.NextDouble() < _bot.LateRate)
        {
            _early = false;
            _late = true;
        }
    }

    private void Watch(RevealShown shown)
    {
        RevealEvent seen = shown.Reveal.Source;
        double onset = shown.Reveal.ShownAt + Math.Max(_bot.ReactionMin, Normal(_bot.ReactionMean, _bot.ReactionSd));

        // Teammates are drawn differently, so a player who is paying attention can tell.
        if (seen.Friendly && _rng.NextDouble() < _bot.FakeRead)
        {
            _plans.Add((onset, now =>
            {
                Say("hold", now);
                _orderedSite = null;        // the hold cancelled the rotation, so it has to be given again
                PlanOrder(now);
            }));
            return;
        }

        if (seen.Friendly && !_bot.CallsUnreadFake)
        {
            return;
        }

        _plans.Add((onset, now =>
        {
            Believe(seen.Zone);
            Say(CallText(seen), now);
            if (_bot.PushesMid && !seen.Friendly && seen.Zone == ZoneId.MID)
            {
                PushThenOrder(now);
            }
            else
            {
                PlanOrder(now);
            }
        }));
    }

    private void PushThenOrder(double now) =>
        _plans.Add((now + _bot.OrderAfterCall, at =>
        {
            Say("push mid", at);
            _orderedSite = null;        // the push replaced the rotation, so it has to be given again
            PlanOrder(at);
        }));

    private void PlanOrder(double now)
    {
        if (!_early)
        {
            return;
        }

        _plans.Add((now + _bot.OrderAfterCall, at =>
        {
            if (Believed() is ZoneId site && site != _orderedSite)
            {
                _orderedSite = site;
                Say(Rotate(site), at);
            }
        }));
    }

    /// <summary>Only a push approach points at a site; a lurker sighting does not.</summary>
    private void Believe(ZoneId zone)
    {
        foreach (ZoneId site in new[] { ZoneId.A_SITE, ZoneId.B_SITE })
        {
            if (zone == site || _arena.ApproachZones(site).Contains(zone))
            {
                _latestSite = site;
                _ = site == ZoneId.A_SITE ? _seenA++ : _seenB++;
            }
        }
    }

    private ZoneId? Believed() =>
        _seenA > _seenB ? ZoneId.A_SITE : _seenB > _seenA ? ZoneId.B_SITE : _latestSite;

    private string CallText(RevealEvent seen)
    {
        ZoneId zone = seen.Zone;
        if (_rng.NextDouble() >= _bot.Accuracy)
        {
            IReadOnlyList<ZoneId> others = _bot.NearMisses
                ? _arena.Neighbours(seen.Zone)
                : Zones.Where(z => z != seen.Zone).ToArray();
            zone = others[_rng.Next(others.Count)];
        }

        if (_rng.NextDouble() >= _bot.CountRate)
        {
            return Rig.Words(zone);
        }

        bool right = _bot.CountAlwaysRight || _rng.NextDouble() < _bot.Accuracy;
        int count = right ? seen.Count : seen.Count == 1 ? 2 : seen.Count - 1;
        string word = count switch { 1 => "one", 2 => "two", 3 => "three", 4 => "four", _ => "five" };

        // Zone first: "stack b main" style clashes with orders cannot happen this way round.
        return $"{Rig.Words(zone)} {word}";
    }

    private static string Rotate(ZoneId site) => site == ZoneId.A_SITE ? "rotate a" : "rotate b";

    private void Tap(double now)
    {
        _outbox.Add(new ButtonPressed(now));
        _outbox.Add(new ButtonReleased(now));
    }

    private void Say(string text, double onset)
    {
        Tap(onset);
        _plans.Add((onset + _bot.SpeechDelay, now => _outbox.Add(new SpeechFinal(now, onset, text, 0.9f))));
    }

    private double Normal(double mean, double sd)
    {
        double u = 1 - _rng.NextDouble();
        double v = _rng.NextDouble();
        return mean + (sd * Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v));
    }
}

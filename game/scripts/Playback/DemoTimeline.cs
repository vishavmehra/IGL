using System;
using System.Collections.Generic;
using System.Linq;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Rounds;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Core.Voice;

namespace IGL.Game.Playback;

/// <summary>
/// The attract demo (design-doc 16, flow 7.3): two scripted rounds written as recordings, so the arena
/// views play them like any replay. The squad moves by Core's own orders and movement. No engine, board
/// or log is involved, so nothing a demo does can be saved.
/// </summary>
public static class DemoTimeline
{
    // Display timing only: each commander line gets room before the next.
    private const double Length = 10.8;
    private const double FightAt = 8.2;      // after RotationSeconds from the rotate at 2.8
    private const double RevealSeconds = 2.6;
    private const int Ticks = 60;

    private sealed record Cue(double At, string? Line = null, ZoneId? Reveal = null, int Count = 0,
                              ZoneId? Call = null, OrderId? Order = null);

    private static readonly (ZoneId Site, int Attackers, Cue[] Cues)[] Rounds =
    {
        (ZoneId.A_SITE, 2, new Cue[]
        {
            new(0.8, Reveal: ZoneId.A_LONG, Count: 2),
            new(1.6, "VC_TWO_A_LONG", Call: ZoneId.A_LONG),
            new(2.8, "VC_ROTATE_A", Order: OrderId.ROTATE_A),
            new(4.6, Reveal: ZoneId.MID, Count: 1),
            new(5.4, "VC_ONE_MID", Call: ZoneId.MID),
        }),
        (ZoneId.B_SITE, 3, new Cue[]
        {
            new(0.8, Reveal: ZoneId.VENT, Count: 3),
            new(1.6, "VC_THREE_VENT", Call: ZoneId.VENT),
            new(2.8, "VC_ROTATE_B", Order: OrderId.ROTATE_B),
            new(5.4, "VC_HOLD"),
        }),
    };

    public static int Count => Rounds.Length;

    public static double Seconds => Length;

    public static MatchRecorder Build(int index, ArenaGraph arena, Balance cfg)
    {
        var (site, attackers, cues) = Rounds[index];
        var recording = new MatchRecorder();
        var squad = SquadMovement.Default(arena);
        var reveals = new List<RevealInstance>();
        var events = new List<GameEvent>();
        var sheet = new ScoreSheet();
        double hit = cues.Where(c => c.Order is not null).Select(c => c.At + cfg.RotationSeconds).First();
        int next = 0;
        bool fought = false;

        for (int tick = 0; tick <= (int)(Length * Ticks); tick++)
        {
            double now = (double)tick / Ticks;
            events.Clear();
            SquadMovement.Advance(squad, now - squad.Time);
            while (next < cues.Length && cues[next].At <= now)
            {
                Play(cues[next++], now, squad, reveals, events, arena, cfg);
            }

            foreach (var reveal in reveals)
            {
                if (reveal.HiddenAt <= now && reveal.HiddenAt > now - (1.0 / Ticks))
                {
                    events.Add(new RevealHidden(now, reveal.Id));
                }
            }

            if (!fought && now >= FightAt)
            {
                fought = true;
                events.Add(new FightResolved(now, site, true, 1, attackers));
                events.Add(new RoundEnded(now, 0, true, 0));
            }

            recording.Record(events, new SessionView(
                now, fought ? Phase.RoundResolve : Phase.RoundLive, null, 0, false,
                fought ? null : Math.Max(0, hit - now),
                reveals.Where(r => r.ShownAt <= now && now < r.HiddenAt)
                    .Select(r => new RevealView(r.Id, r.Source.Zone, r.Source.Count, false, r.HiddenAt - now))
                    .ToArray(),
                squad.Bots.Select(b => new BotView(b.Id, b.Position, b.Destination, b.Order,
                    BehaviourTree.Evaluate(b, squad.Time, fought && b.Destination == site && squad.Time >= b.ArriveAt)))
                    .ToArray(),
                sheet, 0, null, null, Array.Empty<string>(), null));
        }

        return recording;
    }

    private static void Play(Cue cue, double now, SquadState squad, List<RevealInstance> reveals,
                             List<GameEvent> events, ArenaGraph arena, Balance cfg)
    {
        if (cue.Reveal is { } zone)
        {
            var source = new RevealEvent(now, zone, cue.Count, false, RevealSeconds);
            var reveal = new RevealInstance(source, reveals.Count, now, false);
            reveals.Add(reveal);
            events.Add(new RevealShown(now, reveal));
        }

        if (cue.Call is { } called)
        {
            // No points: a demo must not show a score nobody made.
            events.Add(new CallScored(now, new CallRecord(
                CallRecord.NoReveal, now, 0, called, null, CallVerdict.Correct, 0)));
        }

        if (cue.Order is { } order)
        {
            var plans = Orders.Plan(order, squad, now, arena, cfg);
            SquadMovement.Apply(squad, plans);
            events.Add(new OrderAccepted(now, order, true, nameof(BotId.Nova)));
            events.Add(new SquadPlanChanged(now, plans));
        }

        if (cue.Line is { } line)
        {
            events.Add(new VoiceLineRequested(now, line, VoiceLines.Commander));
        }
    }
}

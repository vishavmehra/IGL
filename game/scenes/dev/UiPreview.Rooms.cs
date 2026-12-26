using System.Collections.Generic;
using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Core.Squad;

namespace IGL.Game.Dev;

/// <summary>The cases that show revealed figures with squad pieces standing in the way.</summary>
public sealed partial class UiPreview
{
    private void Rooms()
    {
        // Each zone with three figures and all four pieces standing in it.
        for (int z = 0; z < 9; z++)
        {
            var zone = (ZoneId)z;
            var bots = new List<BotView>();
            for (int i = 0; i < 4; i++)
            {
                bots.Add(new BotView((BotId)i, Arena.Center(zone), zone, null, BotActivity.Holding));
            }

            var seen = new[] { new RevealView(z, zone, 3, false, 2) };
            _cases.Add(new("room_" + z, State(Phase.RoundLive, hit: 6.1, round: 1) with { Bots = bots.ToArray(), Reveals = seen }, 1.2,
                After: () => Emit(new CallScored(0, new CallRecord(seen[0].Id, 0, 0.5, zone, 3, CallVerdict.Correct, 248)))));
        }

        // Two reveals at once, a friend among them, with the key caps of keyboard mode on the names.
        var four = new List<BotView>();
        for (int i = 0; i < 4; i++)
        {
            four.Add(new BotView((BotId)i, Arena.Center(ZoneId.A_SITE), ZoneId.A_SITE, null, BotActivity.Holding));
        }

        _cases.Add(new("room_pair", State(Phase.RoundLive, hit: 6.1, round: 1, keyboard: true) with
        {
            Bots = four.ToArray(),
            Reveals = new[] { new RevealView(1, ZoneId.A_SITE, 2, true, 2), new RevealView(2, ZoneId.A_SHORT, 1, false, 2) },
        }, 1.2));
    }
}

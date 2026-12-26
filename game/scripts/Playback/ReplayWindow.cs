using System;
using IGL.Core.Rules;
using IGL.Core.Session;

namespace IGL.Game.Playback;

/// <summary>
/// The stretch of the recording to play. ClipOnset names the player's recording and ClipAt the moment
/// it was spoken; TeamVoices is for a replay with no recording to play, where the teammates are heard instead.
/// </summary>
public sealed record ReplayWindow(double From, double To, double? ClipAt, double? ClipOnset, bool TeamVoices)
{
    private const double Before = 2;       // design-doc 17 / flow 7.1
    private const double After = 4;
    private const double BeforeFight = 4;  // long enough to see the squad arrive
    private const double AfterFight = 2;

    /// <summary>Null when nothing was recorded that could be shown. No hasClip means every call has one.</summary>
    public static ReplayWindow? Choose(CallRecord? best, MatchRecorder recorded, Func<double, bool>? hasClip = null)
    {
        if (best is not null && Clamp(recorded, best.OnsetAt, Before, After) is { } call)
        {
            bool heard = hasClip?.Invoke(best.OnsetAt) ?? true;
            double? clip = heard ? best.OnsetAt : null;
            return new ReplayWindow(call.From, call.To, clip, clip, !heard);
        }

        // The best squad moment: the last fight won, or failing that the last fight.
        double? fightAt = null;
        bool won = false;
        for (int i = 0; i < recorded.Events.Count; i++)
        {
            if (recorded.Events[i].Item is FightResolved fight && (fight.DefendersWon || !won))
            {
                fightAt = recorded.Events[i].At;
                won = fight.DefendersWon;
            }
        }

        return fightAt is { } at && Clamp(recorded, at, BeforeFight, AfterFight) is { } moment
            ? new ReplayWindow(moment.From, moment.To, null, null, true)
            : null;
    }

    // Kept inside one round: the squad jumps back to its start between rounds.
    private static (double From, double To)? Clamp(MatchRecorder recorded, double at, double before, double after)
    {
        var frames = recorded.Frames;
        int anchor = frames.LastAt(at);
        if (anchor < 0)
        {
            return null;
        }

        int round = frames[anchor].Item.RoundIndex;
        int first = anchor;
        while (first > 0 && frames[first - 1].At >= at - before && frames[first - 1].Item.RoundIndex == round)
        {
            first--;
        }

        int last = anchor;
        while (last + 1 < frames.Count && frames[last + 1].At <= at + after && frames[last + 1].Item.RoundIndex == round)
        {
            last++;
        }

        return (Math.Max(frames[first].At, at - before), Math.Max(frames[last].At, at));
    }
}

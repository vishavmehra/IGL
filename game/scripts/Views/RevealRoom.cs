using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>
/// Drawing only: while something is revealed, squad pieces that would stand in front of it, behind it or
/// on its badge, tick or names step to the nearest clear deck. Measured on screen, where covering happens.
/// </summary>
internal sealed class RevealRoom
{
    private const int Bots = 4;
    private const int Step = 20; // plane units between the places tried
    private const int Reach = 440;

    private static readonly Vector2[] Nearby = BuildNearby();

    private readonly List<Rect2> _figures = new(); // figures, badges, ticks: never covered
    private readonly List<Rect2> _text = new();    // points and zone names: given up only when the deck is full
    private readonly List<Rect2> _bodies = new();
    private readonly Vector2[] _wanted = new Vector2[Bots];
    private readonly Vector2[] _place = new Vector2[Bots];

    /// <summary>Rewrites the targets of the pieces that are in the way; the rest stay where they are.</summary>
    public void StepAside(SkyStage stage, SessionView view, Vector2[] target)
    {
        if (view.Reveals.Count == 0)
        {
            return;
        }

        Reserve(stage, view);
        _bodies.Clear();

        // Pieces already clear keep their place and are obstacles for the others.
        var waiting = 0;
        for (var i = 0; i < view.Bots.Count; i++)
        {
            var id = (int)view.Bots[i].Bot;
            if (Clear(stage, target[id], true))
            {
                _bodies.Add(Body(stage, target[id]));
                _wanted[id] = _place[id] = target[id];
            }
            else
            {
                waiting |= 1 << id;
            }
        }

        for (var id = 0; id < Bots; id++)
        {
            if ((waiting & (1 << id)) == 0)
            {
                continue;
            }

            // Last frame's answer first, so a piece does not hop between two good places.
            if (_wanted[id].DistanceTo(target[id]) > 5f || !Free(stage, _place[id], false))
            {
                _wanted[id] = target[id];
                _place[id] = Find(stage, target[id]);
            }

            target[id] = _place[id];
            _bodies.Add(Body(stage, target[id]));
        }
    }

    private Vector2 Find(SkyStage stage, Vector2 from)
    {
        foreach (var keepText in new[] { true, false })
        {
            foreach (var offset in Nearby)
            {
                if (Free(stage, from + offset, keepText))
                {
                    return from + offset;
                }
            }
        }

        return from;
    }

    private bool Free(SkyStage stage, Vector2 plane, bool keepText) =>
        OnDeck(plane) && Clear(stage, plane, keepText) && !Hits(_bodies, Body(stage, plane));

    private bool Clear(SkyStage stage, Vector2 plane, bool keepText)
    {
        var foot = stage.ScreenOf(plane, 0f);
        var k = Size(stage);
        var piece = new Rect2(foot.X - (40 * k), foot.Y - (92 * k), 80 * k, 136 * k); // with its call-sign
        return !Hits(_figures, piece) && !(keepText && Hits(_text, piece));
    }

    private static Rect2 Body(SkyStage stage, Vector2 plane)
    {
        var foot = stage.ScreenOf(plane, 0f);
        var k = Size(stage);
        return new Rect2(foot.X - (36 * k), foot.Y - (78 * k), 72 * k, 108 * k);
    }

    // The start screen's lens is wider, so everything standing on the table is this much smaller.
    private static float Size(SkyStage stage) => stage.Aside ? 0.65f : 1f;

    private static bool Hits(List<Rect2> rects, Rect2 r)
    {
        foreach (var other in rects)
        {
            if (other.Intersects(r))
            {
                return true;
            }
        }

        return false;
    }

    private static bool OnDeck(Vector2 plane)
    {
        foreach (var zone in ArenaLayout.Zones)
        {
            if (Geometry2D.IsPointInPolygon(plane, zone.Outline))
            {
                return true;
            }
        }

        return false;
    }

    // Everything a piece must keep off: figures, badges, ticks and the zone names.
    private void Reserve(SkyStage stage, SessionView view)
    {
        _figures.Clear();
        _text.Clear();
        foreach (var reveal in view.Reveals)
        {
            var count = Math.Min(reveal.Count, RevealPoints.For(reveal.Zone).Count);
            for (var f = 0; f < count; f++)
            {
                var feet = stage.ScreenOf(EnemyView.Spot(reveal.Zone, f, count), 0f);
                var k = Size(stage);
                _figures.Add(new Rect2(feet.X - (36 * k), feet.Y - (90 * k), 72 * k, 105 * k));
            }

            _figures.Add(Around(EnemyView.BadgeAt(stage, reveal.Zone, count), 46));
            _figures.Add(Around(ImpactMarks.Tick(stage, reveal.Zone), 26));
            var points = ImpactMarks.Points(stage, reveal.Zone);
            _text.Add(new Rect2(points.X - 75, points.Y - 45, 150, 80)); // the points rise as they show
        }

        for (var i = 0; i < ArenaLayout.Zones.Length; i++)
        {
            var zone = ArenaLayout.Zones[i];
            var at = stage.ScreenOf(zone.Label, zone.Lift);
            var width = MapDraw.TitleWidth(Strings.Get("ZONE_" + (ZoneId)i), zone.FontSize) + (view.KeyboardMode ? 43 : 0);
            _text.Add(new Rect2(at.X - (width / 2), at.Y - (zone.FontSize / 2f), width, zone.FontSize));
        }
    }

    private static Rect2 Around(Vector2 centre, float radius) =>
        new(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);

    private static Vector2[] BuildNearby()
    {
        var list = new List<Vector2>();
        for (var x = -Reach; x <= Reach; x += Step)
        {
            for (var y = -Reach; y <= Reach; y += Step)
            {
                list.Add(new Vector2(x, y));
            }
        }

        // Nearest first; sideways before up and down, which keeps a row a row.
        list.Sort((a, b) => (a.X * a.X + (2 * a.Y * a.Y)).CompareTo(b.X * b.X + (2 * b.Y * b.Y)));
        return list.ToArray();
    }
}

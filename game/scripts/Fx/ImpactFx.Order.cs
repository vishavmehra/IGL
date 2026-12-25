using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Views;

namespace IGL.Game.Fx;

/// <summary>"They obeyed me": a ping on every teammate, then a sweep along each planned route.</summary>
public sealed partial class ImpactFx
{
    private const float OrderSeconds = 1.5f;
    private const float SweepSeconds = 0.55f; // the whole route is shown well within one second
    private const float TailShare = 0.45f;
    private const int Bots = 4;
    private const int Waypoints = 16;
    private const int SpawnBit = 1 << 9;

    private static readonly Rect2 SpawnPad = new(780, 946, 360, 68); // as ArenaView draws it

    private readonly Vector2[] _bots = new Vector2[Bots];
    private readonly Vector2[,] _route = new Vector2[Bots, Waypoints];
    private readonly float[,] _along = new float[Bots, Waypoints]; // distance from the start
    private readonly int[] _length = new int[Bots];
    private readonly Vector2[][] _rims = new Vector2[9][];
    private int _botCount;
    private int _destinations; // one bit per zone, plus SpawnBit
    private float _orderAge = OrderSeconds;

    private void BuildRims()
    {
        for (var i = 0; i < _rims.Length; i++)
        {
            var outline = ArenaLayout.Zones[i].Outline;
            _rims[i] = new Vector2[outline.Length + 1];
            outline.CopyTo(_rims[i], 0);
            _rims[i][outline.Length] = outline[0];
        }
    }

    private void RememberBots(SessionView view)
    {
        _botCount = Mathf.Min(view.Bots.Count, Bots);
        for (var i = 0; i < _botCount; i++)
        {
            _bots[i] = ArenaLayout.ToGodot(view.Bots[i].Position);
        }
    }

    /// <summary>Also covers a repeated order or a hold, which may move nobody.</summary>
    private void Acknowledge()
    {
        System.Array.Clear(_length);
        _destinations = 0;
        _orderAge = 0f;
        Wake();
    }

    private void StartSweep(IReadOnlyList<BotPlan> plans)
    {
        Acknowledge();
        foreach (var plan in plans)
        {
            var bot = (int)plan.Bot;
            var count = Mathf.Min(plan.Path.Count, Waypoints);
            _length[bot] = count;
            for (var i = 0; i < count; i++)
            {
                _route[bot, i] = ArenaLayout.ToGodot(plan.Path[i]);
                _along[bot, i] = i == 0 ? 0f : _along[bot, i - 1] + _route[bot, i - 1].DistanceTo(_route[bot, i]);
            }

            _destinations |= plan.Destination is { } zone ? 1 << (int)zone : SpawnBit;
        }
    }

    private void DrawOrder()
    {
        if (_orderAge >= OrderSeconds)
        {
            return;
        }

        var alpha = Fade(_orderAge, OrderSeconds);
        var head = ReducedMotion ? 1f : Mathf.Clamp(_orderAge / SweepSeconds, 0f, 1f);
        head = Mathf.SmoothStep(0f, 1f, head);

        for (var i = 0; i < _botCount; i++)
        {
            // One ring per teammate: "heard you".
            var ping = ReducedMotion ? 1f : EaseOut(_orderAge / 0.3f);
            var fade = Mathf.Clamp(1f - (_orderAge / 0.7f), 0f, 1f);
            DrawArc(_bots[i], Mathf.Lerp(20f, 44f, ping), 0f, Mathf.Tau, 40, new Color(Palette.CloudWhite, fade), 4f, true);
        }

        for (var bot = 0; bot < Bots; bot++)
        {
            var count = _length[bot];
            if (count < 2)
            {
                continue;
            }

            var total = _along[bot, count - 1];
            var front = total * head;
            DrawRoute(bot, 0f, front, new Color(Palette.SkyBlue, alpha * 0.55f), 5f);
            if (ReducedMotion || _orderAge >= SweepSeconds)
            {
                continue;
            }

            var back = Mathf.Max(0f, front - (total * TailShare));
            DrawRoute(bot, back, front, new Color(Palette.SkyBlue, alpha), 12f);
            DrawRoute(bot, Mathf.Max(back, front - 60f), front, new Color(Palette.CloudWhite, alpha), 8f);
        }

        // Destinations close in as the sweep lands.
        var landed = ReducedMotion ? alpha : alpha * Mathf.Clamp((_orderAge - (SweepSeconds * 0.6f)) / 0.2f, 0f, 1f);
        if (landed <= 0f)
        {
            return;
        }

        var grow = ReducedMotion ? 0f : 1f - EaseOut((_orderAge - (SweepSeconds * 0.6f)) / 0.35f);
        var colour = new Color(Palette.SkyBlue, landed);
        for (var i = 0; i < _rims.Length; i++)
        {
            if ((_destinations & (1 << i)) != 0)
            {
                DrawZoneRim(i, 1f + (grow * 0.12f), colour, 8f);
            }
        }

        if ((_destinations & SpawnBit) != 0)
        {
            DrawRect(SpawnPad.Grow(grow * 20f), colour, false, 8f);
        }
    }

    private void DrawRoute(int bot, float from, float to, Color colour, float width)
    {
        for (var i = 1; i < _length[bot]; i++)
        {
            var start = _along[bot, i - 1];
            var end = _along[bot, i];
            if (end <= from || start >= to || end <= start)
            {
                continue;
            }

            var a = _route[bot, i - 1];
            var b = _route[bot, i];
            DrawLine(
                a.Lerp(b, Mathf.Clamp((from - start) / (end - start), 0f, 1f)),
                a.Lerp(b, Mathf.Clamp((to - start) / (end - start), 0f, 1f)),
                colour, width, true);
        }
    }

    /// <summary>A zone's outline scaled about its middle. Leaves the draw transform reset.</summary>
    private void DrawZoneRim(int zone, float scale, Color colour, float width)
    {
        var centre = ArenaLayout.ToGodot(_arena!.Center((ZoneId)zone));
        DrawSetTransform(centre * (1f - scale), 0f, new Vector2(scale, scale));
        DrawPolyline(_rims[zone], colour, width, true);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}

using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Stage;
using IGL.Game.Views;

namespace IGL.Game.Fx;

/// <summary>"They obeyed me": a ping on every teammate, then a sweep of light along each route.</summary>
public sealed partial class ImpactFx
{
    private const float OrderSeconds = 1.5f;
    private const float SweepSeconds = 0.55f; // the whole route is shown well within one second
    private const float TailShare = 0.45f;
    private const int Bots = 4;
    private const int SpawnBit = 1 << 9;

    private readonly Vector2[] _bots = new Vector2[Bots];
    private readonly GroundFx.Ribbon[] _routes = new GroundFx.Ribbon[Bots];
    private readonly GroundFx.Ribbon[] _heads = new GroundFx.Ribbon[Bots];
    private readonly GroundFx.Disc[] _pings = new GroundFx.Disc[Bots];
    private readonly GroundFx.Ribbon[] _goals = new GroundFx.Ribbon[10];
    private readonly bool[] _planned = new bool[Bots];
    private int _botCount;
    private int _destinations; // one bit per zone, plus SpawnBit
    private float _orderAge = OrderSeconds;

    private void BuildOrder()
    {
        for (var i = 0; i < Bots; i++)
        {
            _routes[i] = _stage.Ground.NewRibbon();
            _routes[i].Style(Palette.SkyBlue);
            _heads[i] = _stage.Ground.NewRibbon();
            _heads[i].Style(Palette.SkyBlue, tip: 0.8f);
            _pings[i] = _stage.Ground.NewDisc();
            _pings[i].Style(Palette.CloudWhite, 0.14f);
        }

        for (var i = 0; i < _goals.Length; i++)
        {
            _goals[i] = Loop(i < 9 ? ArenaLayout.Zones[i].Outline : Stronghold.Spawn, 0.16f);
            _goals[i].Style(Palette.SkyBlue);
        }
    }

    private GroundFx.Ribbon Loop(Vector2[] outline, float width)
    {
        var path = new Vector2[outline.Length + 1];
        outline.CopyTo(path, 0);
        path[outline.Length] = outline[0];
        var ribbon = _stage.Ground.NewRibbon();
        ribbon.Lay(path, width, 0.05f);
        return ribbon;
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
        System.Array.Clear(_planned);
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
            var path = new Vector2[plan.Path.Count];
            for (var i = 0; i < path.Length; i++)
            {
                path[i] = ArenaLayout.ToGodot(plan.Path[i]);
            }

            _routes[bot].Lay(path, 0.09f, 0.045f);
            _heads[bot].Lay(path, 0.24f, 0.055f);
            _planned[bot] = _routes[bot].Length > 0f;
            _destinations |= plan.Destination is { } zone ? 1 << (int)zone : SpawnBit;
        }
    }

    private void ShowOrder()
    {
        var on = _orderAge < OrderSeconds;
        var alpha = on ? Fade(_orderAge, OrderSeconds) : 0f;
        var head = ReducedMotion ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp(_orderAge / SweepSeconds, 0f, 1f));
        for (var i = 0; i < Bots; i++)
        {
            // One ring per teammate: "heard you".
            var ping = ReducedMotion ? 1f : EaseOut(_orderAge / 0.3f);
            var fade = on && i < _botCount ? Mathf.Clamp(1f - (_orderAge / 0.7f), 0f, 1f) : 0f;
            _pings[i].Show(Ground(_bots[i], 0.05f), Mathf.Lerp(0.25f, 0.7f, ping), fade);

            if (!on || !_planned[i])
            {
                _routes[i].Visible = false;
                _heads[i].Visible = false;
                continue;
            }

            var total = _routes[i].Length;
            var front = total * head;
            _routes[i].Show(0f, front, alpha * 0.6f);
            var sweeping = !ReducedMotion && _orderAge < SweepSeconds + 0.1f;
            _heads[i].Show(Mathf.Max(0f, front - (total * TailShare)), front, sweeping ? alpha : 0f);
        }

        // Destinations light up as the sweep lands.
        var landed = ReducedMotion ? alpha : alpha * Mathf.Clamp((_orderAge - (SweepSeconds * 0.6f)) / 0.2f, 0f, 1f);
        for (var i = 0; i < _goals.Length; i++)
        {
            var bit = i < 9 ? 1 << i : SpawnBit;
            if (landed > 0f && (_destinations & bit) != 0)
            {
                _goals[i].Show(0f, _goals[i].Length, landed);
            }
            else
            {
                _goals[i].Visible = false;
            }
        }
    }
}

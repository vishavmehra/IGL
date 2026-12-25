using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Four bots with call-signs. Core owns positions; this only smooths them and draws trails.</summary>
public partial class SquadView : Node2D, IGameView
{
    private const int Bots = 4;
    private const float SlotSpacing = 88f;   // wide enough for two call-signs side by side
    private const float RestLift = -12f;    // keeps call-signs clear of silhouettes standing below a zone centre
    private const float ChevronSpacing = 34f;
    private const float Smoothing = 14f;
    private const float SnapDistance = 400f; // a jump this big is a new round, not movement
    private const int NameSize = 24;
    private const float NameGap = 12f;
    private const float NameBaseline = 23f;  // inside a name line, which starts 20 px under its bot

    private static readonly Vector2[] Arrow = { new(-10, 6), new(0, -6), new(10, 6) };

    private readonly string[] _names = new string[Bots];
    private readonly Vector2[] _shown = new Vector2[Bots];
    private readonly Vector2[] _target = new Vector2[Bots];
    private readonly Vector2[] _core = new Vector2[Bots];
    private readonly float[] _facing = new float[Bots];
    private readonly int[] _group = new int[Bots];
    private readonly BotActivity[] _activity = new BotActivity[Bots];
    private readonly IReadOnlyList<ArenaPoint>?[] _paths = new IReadOnlyList<ArenaPoint>?[Bots];
    private bool _visible;
    private float _clock;

    public void Bind(IGameHost host)
    {
        ZIndex = -1;
        for (var i = 0; i < Bots; i++)
        {
            _names[i] = ((BotId)i).ToString().ToUpperInvariant();
        }
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case SquadPlanChanged changed:
                foreach (var plan in changed.Plans)
                {
                    _paths[(int)plan.Bot] = plan.Path;
                }

                break;
            case RoundEnded or ResetCompleted:
                System.Array.Clear(_paths);
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        var appearing = !_visible;
        Visible = MapDraw.InMatch(view.Phase);
        _visible = view.Bots.Count > 0;
        for (var i = 0; i < view.Bots.Count; i++)
        {
            var bot = view.Bots[i];
            var id = (int)bot.Bot;
            var at = ArenaLayout.ToGodot(bot.Position);
            var step = at - _core[id];
            if (bot.Activity == BotActivity.Moving && step.LengthSquared() > 0.25f && step.Length() < SnapDistance)
            {
                _facing[id] = step.Angle() + (Mathf.Pi / 2f);
            }
            else if (bot.Activity != BotActivity.Moving)
            {
                _facing[id] = 0f;
            }

            _core[id] = at;
            _activity[id] = bot.Activity;
        }

        for (var i = 0; i < view.Bots.Count; i++)
        {
            var id = (int)view.Bots[i].Bot;
            // Display only: Core sends bots with the same order to exactly the same point.
            var lift = _activity[id] == BotActivity.Moving ? 0f : RestLift;
            _target[id] = _core[id] + new Vector2(Offset(view, id), lift);
            if (appearing || _shown[id].DistanceTo(_target[id]) > SnapDistance)
            {
                _shown[id] = _target[id];
            }
        }

        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_visible)
        {
            return;
        }

        _clock += (float)delta;
        var weight = 1f - Mathf.Exp(-Smoothing * (float)delta);
        for (var i = 0; i < Bots; i++)
        {
            _shown[i] = _shown[i].Lerp(_target[i], weight);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_visible)
        {
            return;
        }

        for (var i = 0; i < Bots; i++)
        {
            if (_activity[i] == BotActivity.Moving && _paths[i] is { } path)
            {
                DrawTrail(path, _core[i], _shown[i] - _core[i]);
            }
        }

        for (var i = 0; i < Bots; i++)
        {
            var at = _shown[i];
            if (_activity[i] == BotActivity.Engaging)
            {
                // Static double ring rather than a flash.
                DrawArc(at, 27f, 0f, Mathf.Tau, 32, Palette.Gold, 4f, true);
            }

            MapDraw.FriendlyMarker(this, at, _facing[i]);
        }

        DrawNames();
    }

    /// <summary>
    /// One call-sign under each bot. Where two would collide, those bots share one line under the
    /// group, left to right as they stand.
    /// </summary>
    private void DrawNames()
    {
        for (var i = 0; i < Bots; i++)
        {
            _group[i] = i;
        }

        // Joining two groups widens their line, which can reach a third, so repeat until nothing moves.
        for (var merged = true; merged;)
        {
            merged = false;
            for (var a = 0; a < Bots; a++)
            {
                for (var b = a + 1; b < Bots; b++)
                {
                    if (_group[a] != a || _group[b] != b || !Collide(a, b))
                    {
                        continue;
                    }

                    for (var i = 0; i < Bots; i++)
                    {
                        _group[i] = _group[i] == b ? a : _group[i];
                    }

                    merged = true;
                }
            }
        }

        for (var g = 0; g < Bots; g++)
        {
            if (_group[g] != g)
            {
                continue;
            }

            var line = NameLine(g);
            var x = line.Position.X;
            var drawn = 0;
            for (var n = 0; n < Bots; n++)
            {
                // Next member from the left; bots on the same x keep BotId order.
                var next = -1;
                for (var i = 0; i < Bots; i++)
                {
                    if (_group[i] == g && (drawn & (1 << i)) == 0 && (next < 0 || _shown[i].X < _shown[next].X))
                    {
                        next = i;
                    }
                }

                if (next < 0)
                {
                    break;
                }

                drawn |= 1 << next;
                MapDraw.Text(this, new Vector2(x, line.Position.Y + NameBaseline), _names[next], NameSize,
                    Palette.SkyBlue.Lightened(0.45f));
                x += MapDraw.Width(_names[next], NameSize) + NameGap;
            }
        }
    }

    /// <summary>Whether the two groups' lines cross, or either line covers a marker of the other group.</summary>
    private bool Collide(int a, int b)
    {
        var first = NameLine(a);
        var second = NameLine(b);
        var hit = first.Intersects(second);
        for (var i = 0; i < Bots; i++)
        {
            var marker = new Rect2(_shown[i] - new Vector2(18f, 18f), new Vector2(36f, 36f));
            hit |= (_group[i] == a && second.Intersects(marker)) || (_group[i] == b && first.Intersects(marker));
        }

        return hit;
    }

    /// <summary>Where the call-signs of one group go: centred on its bots, below the lowest of them.</summary>
    private Rect2 NameLine(int group)
    {
        var width = -NameGap;
        var sumX = 0f;
        var count = 0;
        var low = float.MinValue;
        for (var i = 0; i < Bots; i++)
        {
            if (_group[i] != group)
            {
                continue;
            }

            width += MapDraw.Width(_names[i], NameSize) + NameGap;
            sumX += _shown[i].X;
            low = Mathf.Max(low, _shown[i].Y);
            count++;
        }

        return new Rect2((sumX / count) - (width / 2f), low + 20f, width, 28f);
    }

    /// <summary>Bots standing on the same spot are spread in a row, in BotId order.</summary>
    private float Offset(SessionView view, int id)
    {
        var index = 0;
        var total = 0;
        for (var j = 0; j < view.Bots.Count; j++)
        {
            var other = (int)view.Bots[j].Bot;
            if (_core[other].DistanceTo(_core[id]) > 30f)
            {
                continue;
            }

            total++;
            index += other < id ? 1 : 0;
        }

        return (index - ((total - 1) / 2f)) * SlotSpacing;
    }

    /// <summary>Marching chevrons along the part of the planned path the bot has not walked yet.</summary>
    private void DrawTrail(IReadOnlyList<ArenaPoint> path, Vector2 bot, Vector2 offset)
    {
        var segment = 1;
        var best = float.MaxValue;
        for (var i = 1; i < path.Count; i++)
        {
            var closest = Geometry2D.GetClosestPointToSegment(bot, ArenaLayout.ToGodot(path[i - 1]), ArenaLayout.ToGodot(path[i]));
            var distance = closest.DistanceSquaredTo(bot);
            if (distance < best)
            {
                best = distance;
                segment = i;
            }
        }

        var from = bot;
        var carry = 26f + (_clock * 60f % ChevronSpacing);
        for (var i = segment; i < path.Count; i++)
        {
            var to = ArenaLayout.ToGodot(path[i]);
            var length = from.DistanceTo(to);
            var direction = from.DirectionTo(to);
            for (; carry < length; carry += ChevronSpacing)
            {
                DrawSetTransform(from + (direction * carry) + offset, direction.Angle() + (Mathf.Pi / 2f), Vector2.One);
                DrawPolyline(Arrow, new Color(Palette.SkyBlue, 0.85f), 5f, true);
            }

            carry -= length;
            from = to;
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}

using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Bridge;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>Four painted pieces with call-signs. Core owns positions; this only gives them weight.</summary>
public partial class SquadView : Node2D, IGameView
{
    private const int Bots = 4;
    private const float SlotSpacing = 82f;
    private const float RestLift = -8f;
    private const float Smoothing = 14f;
    private const float SnapDistance = 400f; // a jump this big is a new round, not movement
    private const float PieceScale = 1.45f;
    private const int NameSize = 30;
    private const float NameGap = 14f;

    private readonly string[] _names = new string[Bots];
    private readonly Vector2[] _shown = new Vector2[Bots];
    private readonly Vector2[] _target = new Vector2[Bots];
    private readonly Vector2[] _core = new Vector2[Bots];
    private readonly Vector2[] _home = new Vector2[Bots]; // the target before any stepping aside
    private readonly Vector2[] _label = new Vector2[Bots];
    private readonly float[] _facing = new float[Bots];
    private readonly float[] _step = new float[Bots];    // walk phase, radians
    private readonly float[] _settle = new float[Bots];  // seconds since arriving
    private readonly int[] _group = new int[Bots];
    private readonly BotActivity[] _activity = new BotActivity[Bots];
    private readonly IReadOnlyList<ArenaPoint>?[] _paths = new IReadOnlyList<ArenaPoint>?[Bots];
    private readonly Node3D[] _pieces = new Node3D[Bots];
    private readonly GroundFx.Ribbon[] _trails = new GroundFx.Ribbon[Bots];
    private readonly GroundFx.Disc[] _bases = new GroundFx.Disc[Bots];
    private readonly RevealRoom _room = new();
    private SkyStage _stage = null!;
    private ArenaGraph _arena = null!;
    private bool _visible;

    public void Bind(IGameHost host)
    {
        ZIndex = -1;
        _arena = host.Arena;
        _stage = SkyStage.Ensure(this);
        _room.Prepare(_stage.Table);
        var shader = GD.Load<Shader>("res://art/shaders/stone.gdshader");
        for (var i = 0; i < Bots; i++)
        {
            _names[i] = ((BotId)i).ToString().ToUpperInvariant();
            _pieces[i] = Pieces.Teammate((BotId)i, shader);
            AddChild(_pieces[i]);
            _trails[i] = _stage.Ground.NewRibbon();
            _trails[i].Style(Palette.SkyBlue, dash: 0.3f, march: 2.2f);
            _bases[i] = _stage.Ground.NewDisc();
            _settle[i] = 1f;
        }
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case SquadPlanChanged changed:
                foreach (var plan in changed.Plans)
                {
                    var bot = (int)plan.Bot;
                    _paths[bot] = plan.Path;
                    var path = new Vector2[plan.Path.Count];
                    for (var i = 0; i < path.Length; i++)
                    {
                        path[i] = ArenaLayout.ToGodot(plan.Path[i]);
                    }

                    _trails[bot].Lay(path, 0.11f, 0.03f);
                }

                break;
            case RoundEnded or ResetCompleted or PhaseChanged { To: Phase.RoundIntro }:
                System.Array.Clear(_paths);
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        var appearing = !_visible;
        Visible = MapDraw.OnTable(view.Phase);
        _visible = view.Bots.Count > 0;
        for (var i = 0; i < view.Bots.Count; i++)
        {
            var bot = view.Bots[i];
            var id = (int)bot.Bot;
            var at = ArenaLayout.ToGodot(bot.Position);
            var step = at - _core[id];
            if (bot.Activity == BotActivity.Moving && step.LengthSquared() > 0.25f && step.Length() < SnapDistance)
            {
                _facing[id] = Mathf.Atan2(step.X, step.Y);
            }
            else if (bot.Activity != BotActivity.Moving)
            {
                _facing[id] = Watching(bot.Position);
            }

            if (_activity[id] == BotActivity.Moving && bot.Activity != BotActivity.Moving)
            {
                _settle[id] = 0f;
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
        }

        // Snap on a jump of the rules' own position only: stepping aside, however far, is a glide.
        var jumped = 0;
        for (var i = 0; i < view.Bots.Count; i++)
        {
            var id = (int)view.Bots[i].Bot;
            if (appearing || _home[id].DistanceTo(_target[id]) > SnapDistance)
            {
                jumped |= 1 << id;
            }

            _home[id] = _target[id];
        }

        _room.StepAside(_stage, view, _target);
        for (var i = 0; i < view.Bots.Count; i++)
        {
            var id = (int)view.Bots[i].Bot;
            if ((jumped & (1 << id)) != 0)
            {
                _shown[id] = _target[id];
                Place(id);
            }
        }
    }

    // Display only: a holding piece looks the way an attack on its spot would most likely come.
    private float Watching(ArenaPoint at)
    {
        var here = ArenaLayout.ToGodot(at);
        float Distance(ZoneId zone) => here.DistanceSquaredTo(ArenaLayout.ToGodot(_arena.Center(zone)));

        var standing = ZoneId.A_SITE;
        foreach (var zone in new[] { ZoneId.A_SHORT, ZoneId.MID, ZoneId.B_SITE })
        {
            standing = Distance(zone) < Distance(standing) ? zone : standing;
        }

        ZoneId threat;
        if (standing is ZoneId.A_SITE or ZoneId.B_SITE)
        {
            var approaches = _arena.ApproachZones(standing);
            threat = Distance(approaches[0]) <= Distance(approaches[1]) ? approaches[0] : approaches[1];
        }
        else
        {
            // A short is reached through mid, mid from the tower beyond it; spawn looks up the middle.
            threat = standing == ZoneId.MID && Distance(ZoneId.MID) < 100f * 100f ? ZoneId.TOWER : ZoneId.MID;
        }

        var to = ArenaLayout.ToGodot(_arena.Center(threat)) - here;
        return Mathf.Atan2(to.X, to.Y);
    }

    public override void _Process(double delta)
    {
        var on = _visible && Visible;
        var step = (float)delta;
        var weight = 1f - Mathf.Exp(-Smoothing * step);
        for (var i = 0; i < Bots; i++)
        {
            _pieces[i].Visible = on;
            _shown[i] = _shown[i].Lerp(_target[i], weight);
            _step[i] = _activity[i] == BotActivity.Moving ? _step[i] + (step * 13f) : 0f;
            _settle[i] += step;
            if (on)
            {
                Place(i);
                Mark(i);
                continue;
            }

            _trails[i].Visible = false;
            _bases[i].Visible = false;
        }

        if (on)
        {
            QueueRedraw();
        }
    }

    // Position, turn and weight: a hop while walking, a squash and small overshoot on arrival.
    private void Place(int i)
    {
        var hop = _stage.ReducedMotion ? 0f : Mathf.Abs(Mathf.Sin(_step[i])) * 0.085f;
        var lean = _stage.ReducedMotion || _activity[i] != BotActivity.Moving ? 0f : 0.14f;
        var squash = 0f;
        if (!_stage.ReducedMotion && _settle[i] < 0.45f)
        {
            squash = Mathf.Sin(_settle[i] / 0.45f * Mathf.Tau * 1.5f) * (1f - (_settle[i] / 0.45f)) * 0.16f;
        }

        var yaw = Mathf.LerpAngle(_pieces[i].Rotation.Y, _facing[i], 0.22f);
        _pieces[i].Position = SkyStage.To3D(_shown[i], _stage.Table.HeightAt(_shown[i]) + hop);
        _pieces[i].Rotation = new Vector3(lean, yaw, 0f);
        _pieces[i].Scale = new Vector3(1f + (squash * 0.6f), 1f - squash, 1f + (squash * 0.6f)) * PieceScale;
    }

    private void Mark(int i)
    {
        var deck = SkyStage.To3D(_shown[i], _stage.Table.HeightAt(_shown[i]) + 0.025f);
        var engaging = _activity[i] == BotActivity.Engaging;
        _bases[i].Style(engaging ? Palette.Gold : Palette.SkyBlue, engaging ? 0.16f : 0.09f);
        _bases[i].Show(deck, engaging ? 0.56f : 0.46f, engaging ? 1f : 0.75f);

        if (_activity[i] != BotActivity.Moving || _paths[i] is not { } path)
        {
            _trails[i].Visible = false;
            return;
        }

        _trails[i].Show(Walked(path, _core[i]) + 0.45f, _trails[i].Length, 0.8f);
    }

    // Distance along the planned path, in 3D units, to the point nearest the bot.
    private static float Walked(IReadOnlyList<ArenaPoint> path, Vector2 bot)
    {
        var best = float.MaxValue;
        var walked = 0f;
        var along = 0f;
        for (var i = 1; i < path.Count; i++)
        {
            var a = ArenaLayout.ToGodot(path[i - 1]);
            var closest = Geometry2D.GetClosestPointToSegment(bot, a, ArenaLayout.ToGodot(path[i]));
            var distance = closest.DistanceSquaredTo(bot);
            if (distance < best)
            {
                best = distance;
                walked = along + a.DistanceTo(closest);
            }

            along += a.DistanceTo(ArenaLayout.ToGodot(path[i]));
        }

        return walked / 100f;
    }

    public override void _Draw()
    {
        if (!_visible)
        {
            return;
        }

        for (var i = 0; i < Bots; i++)
        {
            _label[i] = _stage.ScreenOf(_shown[i], 0f) + new Vector2(0, 14);
        }

        DrawNames();
    }

    /// <summary>
    /// One call-sign under each piece. Where two would collide, those bots share one line under the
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
                    if (_group[a] != a || _group[b] != b || !NameLine(a).Intersects(NameLine(b)))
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
                    if (_group[i] == g && (drawn & (1 << i)) == 0 && (next < 0 || _label[i].X < _label[next].X))
                    {
                        next = i;
                    }
                }

                if (next < 0)
                {
                    break;
                }

                drawn |= 1 << next;
                var half = MapDraw.TitleWidth(_names[next], NameSize) / 2f;
                MapDraw.Title(this, new Vector2(x + half, line.GetCenter().Y), _names[next], NameSize,
                    Palette.SkyBlue.Lightened(0.55f));
                x += (half * 2f) + NameGap;
            }
        }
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

            width += MapDraw.TitleWidth(_names[i], NameSize) + NameGap;
            sumX += _label[i].X;
            low = Mathf.Max(low, _label[i].Y);
            count++;
        }

        return new Rect2((sumX / count) - (width / 2f), low, width, 30f);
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
}

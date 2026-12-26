using System.Globalization;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>Reveals: the cloud tears open, red figures stand there (blue rings for decoys), with a count.</summary>
public partial class EnemyView : Node2D, IGameView
{
    private const int Capacity = 8;
    private const int Figures = 4;
    private const float PopSeconds = 0.12f;
    private const float PulseSeconds = 0.6f; // 1.7 Hz, under the 3 Hz photosensitivity limit

    private struct Slot
    {
        public int Id;
        public ZoneId Zone;
        public int Count;
        public bool Friendly;
        public float Left;
        public float Window;
        public float Age;
        public int Body; // which pooled set of figures it holds
    }

    private readonly Slot[] _slots = new Slot[Capacity];
    private readonly Node3D[,] _enemies = new Node3D[Capacity, Figures];
    private readonly Node3D[,] _decoys = new Node3D[Capacity, Figures];
    private readonly GroundFx.Disc[,] _marks = new GroundFx.Disc[Capacity, Figures];
    private readonly GroundFx.Ribbon[] _rims = new GroundFx.Ribbon[Capacity];
    private static readonly string[] Counts = { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
    private SkyStage _stage = null!;
    private int _used;
    private int _taken; // bit per body

    public void Bind(IGameHost host)
    {
        _stage = SkyStage.Ensure(this);
        var shader = GD.Load<Shader>("res://art/shaders/stone.gdshader");
        for (var b = 0; b < Capacity; b++)
        {
            for (var f = 0; f < Figures; f++)
            {
                _enemies[b, f] = Pieces.Enemy(shader);
                _decoys[b, f] = Pieces.Decoy(shader);
                AddChild(_enemies[b, f]);
                AddChild(_decoys[b, f]);
                _marks[b, f] = _stage.Ground.NewDisc();
            }

            _rims[b] = _stage.Ground.NewRibbon();
        }
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case RevealShown shown:
                var r = shown.Reveal;
                Add(r.Id, r.Source.Zone, r.Source.Count, r.Source.Friendly, (float)r.Source.Window);
                break;
            case RevealHidden hidden:
                Remove(hidden.RevealId);
                break;
            case ResetCompleted:
                while (_used > 0)
                {
                    Remove(_slots[0].Id);
                }

                break;
        }
    }

    public void Refresh(SessionView view)
    {
        Visible = MapDraw.OnTable(view.Phase);
        // The practice enemy (id below 0) stays marked until the practice is over.
        var practice = view.Phase == Phase.Briefing;

        // The view is the truth about what is visible; events only supply the full window length.
        for (var i = _used - 1; i >= 0; i--)
        {
            var seen = practice && _slots[i].Id < 0;
            for (var j = 0; j < view.Reveals.Count; j++)
            {
                seen |= view.Reveals[j].Id == _slots[i].Id;
            }

            if (!seen)
            {
                Remove(_slots[i].Id);
            }
        }

        for (var j = 0; j < view.Reveals.Count; j++)
        {
            var r = view.Reveals[j];
            var i = Find(r.Id);
            if (i < 0)
            {
                i = Add(r.Id, r.Zone, r.Count, r.Friendly, (float)r.TimeLeft);
            }

            if (i >= 0)
            {
                // Practice has no clock to beat: its ring stays full.
                _slots[i].Left = practice ? _slots[i].Window : (float)r.TimeLeft;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (_used == 0)
        {
            return;
        }

        for (var i = 0; i < _used; i++)
        {
            _slots[i].Age += (float)delta;
            Pose(in _slots[i]);
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        for (var i = 0; i < _used; i++)
        {
            DrawCount(in _slots[i]);
        }
    }

    private int Find(int id)
    {
        for (var i = 0; i < _used; i++)
        {
            if (_slots[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private int Add(int id, ZoneId zone, int count, bool friendly, float window)
    {
        var i = Find(id);
        if (i >= 0)
        {
            return i;
        }

        if (_used == Capacity)
        {
            return -1;
        }

        var body = 0;
        while ((_taken & (1 << body)) != 0)
        {
            body++;
        }

        _taken |= 1 << body;
        i = _used++;
        _slots[i] = new Slot
        {
            Id = id, Zone = zone, Count = count, Friendly = friendly, Left = window, Window = window, Body = body,
        };

        var colour = friendly ? Palette.SkyBlue : Palette.SignalRed;
        var outline = ArenaLayout.Zones[(int)zone].Outline;
        var loop = new Vector2[outline.Length + 1];
        outline.CopyTo(loop, 0);
        loop[outline.Length] = outline[0];
        _rims[body].Lay(loop, 0.13f, 0.04f);
        _rims[body].Style(colour, dash: friendly ? 0.42f : 0f);
        _rims[body].Show(0f, _rims[body].Length, 0.95f);
        _stage.Clouds.Part(zone, true, colour);
        Pose(in _slots[i]);
        QueueRedraw();
        return i;
    }

    private void Remove(int id)
    {
        var i = Find(id);
        if (i < 0)
        {
            return;
        }

        var slot = _slots[i];
        _slots[i] = _slots[--_used];
        _taken &= ~(1 << slot.Body);
        for (var f = 0; f < Figures; f++)
        {
            _enemies[slot.Body, f].Visible = false;
            _decoys[slot.Body, f].Visible = false;
            _marks[slot.Body, f].Visible = false;
        }

        _rims[slot.Body].Visible = false;
        var still = false;
        for (var k = 0; k < _used; k++)
        {
            still |= _slots[k].Zone == slot.Zone;
        }

        if (!still)
        {
            _stage.Clouds.Part(slot.Zone, false);
        }

        QueueRedraw();
    }

    private void Pose(in Slot slot)
    {
        var points = RevealPoints.For(slot.Zone);
        var count = Mathf.Min(slot.Count, Mathf.Min(points.Count, Figures));
        var colour = slot.Friendly ? Palette.SkyBlue : Palette.SignalRed;
        // Full size almost at once: a reveal is a reaction test, so nothing eases it in slowly.
        var pop = _stage.ReducedMotion ? 1f : Mathf.Clamp(0.6f + (0.4f * slot.Age / PopSeconds), 0f, 1f);
        var drop = _stage.ReducedMotion ? 0f : Mathf.Max(0f, 1f - (slot.Age / PopSeconds)) * 0.35f;
        var phase = slot.Age % PulseSeconds / PulseSeconds;
        for (var f = 0; f < count; f++)
        {
            var plane = Spot(slot.Zone, f, count);
            var height = _stage.Table.HeightAt(plane);
            var figure = slot.Friendly ? _decoys[slot.Body, f] : _enemies[slot.Body, f];
            figure.Visible = Visible;
            figure.Position = SkyStage.To3D(plane, height + drop);
            figure.Scale = Vector3.One * pop * 1.4f;
            _marks[slot.Body, f].Style(colour, 0.14f, slot.Friendly ? 8f : 0f, 0.35f);
            _marks[slot.Body, f].Show(SkyStage.To3D(plane, height + 0.03f), 0.34f + (0.2f * phase), Visible ? 1f - (phase * 0.7f) : 0f);
        }
    }

    // Core's points can run straight down a lane, where tall figures hide each other. Stand the group
    // shoulder to shoulder round the first point instead, so one, two and three count at a glance.
    internal static Vector2 Spot(ZoneId zone, int index, int count)
    {
        var first = ArenaLayout.ToGodot(RevealPoints.For(zone)[0]);
        var row = index - ((count - 1) / 2f);
        return zone == ZoneId.VENT
            ? first + new Vector2(index % 2 == 0 ? -18f : 18f, row * 78f)
            : first + new Vector2(row * (count > 3 ? 56f : 80f), index % 2 * 22f);
    }

    /// <summary>Beside the figures, on the side nearer the middle of the screen, so names stay clear.</summary>
    internal static Vector2 BadgeAt(SkyStage stage, ZoneId zone, int count)
    {
        var left = float.MaxValue;
        var right = float.MinValue;
        var middle = 0f;
        for (var i = 0; i < count; i++)
        {
            var at = stage.ScreenOf(Spot(zone, i, count), 0.65f);
            left = Mathf.Min(left, at.X);
            right = Mathf.Max(right, at.X);
            middle += at.Y / count;
        }

        // The start screen's table is small, so there the badge goes outwards: inwards it lands on names.
        var planeX = ArenaLayout.ToGodot(RevealPoints.For(zone)[0]).X;
        var x = (stage.Aside ? planeX < 960f : planeX > 960f) ? left - 88f : right + 88f;
        return new Vector2(x, middle);
    }

    // A big number beside the group, inside a ring that drains with the time left.
    private void DrawCount(in Slot slot)
    {
        var centre = BadgeAt(_stage, slot.Zone, Mathf.Min(slot.Count, RevealPoints.For(slot.Zone).Count));
        var colour = slot.Friendly ? Palette.SkyBlue : Palette.SignalRed;
        DrawCircle(centre, 38f, new Color(Palette.Navy, 0.94f), true, -1f, true);
        var fraction = slot.Window > 0f ? Mathf.Clamp(slot.Left / slot.Window, 0f, 1f) : 0f;
        DrawArc(centre, 41f, -Mathf.Pi / 2f, (-Mathf.Pi / 2f) + (Mathf.Tau * fraction), 48, colour, 7f, true);
        if (slot.Friendly)
        {
            // A friend is not counted as a threat: the ring shape again, no number.
            DrawArc(centre, 17f, 0f, Mathf.Tau, 32, colour, 9f, true);
            return;
        }

        var text = Counts[Mathf.Clamp(slot.Count, 0, 9)];
        MapDraw.Title(this, centre + new Vector2(0, -2), text, 62, Palette.CloudWhite);
    }
}

using Godot;
using IGL.Core.Arena;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Reveal silhouettes: enemies are triangles, friendlies are circles with a chevron.</summary>
public partial class EnemyView : Node2D, IGameView
{
    private const int Capacity = 8;
    private const float PulseSeconds = 0.6f; // 1.7 Hz, under the 3 Hz photosensitivity limit
    private const float PulseRadius = 48f;

    private struct Slot
    {
        public int Id;
        public ZoneId Zone;
        public int Count;
        public bool Friendly;
        public float Left;
        public float Window;
        public float Age;
    }

    private readonly Slot[] _slots = new Slot[Capacity];
    private readonly Vector2[][] _rims = new Vector2[9][];
    private int _used;

    public void Bind(IGameHost host)
    {
        for (var i = 0; i < _rims.Length; i++)
        {
            var outline = ArenaLayout.Zones[i].Outline;
            _rims[i] = new Vector2[outline.Length + 1];
            outline.CopyTo(_rims[i], 0);
            _rims[i][outline.Length] = outline[0];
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
                _used = 0;
                QueueRedraw();
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        Visible = MapDraw.InMatch(view.Phase);

        // The view is the truth about what is visible; events only supply the full window length.
        for (var i = _used - 1; i >= 0; i--)
        {
            var seen = false;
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
                _slots[i].Left = (float)r.TimeLeft;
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
        }

        QueueRedraw();
    }

    public override void _Draw()
    {
        for (var i = 0; i < _used; i++)
        {
            DrawReveal(in _slots[i]);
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
        if (i < 0)
        {
            if (_used == Capacity)
            {
                return -1;
            }

            i = _used++;
        }

        _slots[i] = new Slot
        {
            Id = id, Zone = zone, Count = count, Friendly = friendly, Left = window, Window = window,
        };
        QueueRedraw();
        return i;
    }

    private void Remove(int id)
    {
        var i = Find(id);
        if (i >= 0)
        {
            _slots[i] = _slots[--_used];
            QueueRedraw();
        }
    }

    private void DrawReveal(in Slot slot)
    {
        var colour = slot.Friendly ? Palette.SkyBlue : Palette.SignalRed;
        DrawPolyline(_rims[(int)slot.Zone], colour, 7f, true);

        var points = RevealPoints.For(slot.Zone);
        var count = Mathf.Min(slot.Count, points.Count);
        var phase = slot.Age % PulseSeconds / PulseSeconds;
        var low = float.MinValue;
        var left = float.MaxValue;
        var right = float.MinValue;
        for (var i = 0; i < count; i++)
        {
            var at = ArenaLayout.ToGodot(points[i]);
            low = Mathf.Max(low, at.Y);
            left = Mathf.Min(left, at.X);
            right = Mathf.Max(right, at.X);
            DrawArc(at, PulseRadius * phase, 0f, Mathf.Tau, 40, new Color(colour, 1f - phase), 4f, true);
            if (slot.Friendly)
            {
                MapDraw.FriendlyMarker(this, at, Mathf.Pi);
            }
            else
            {
                MapDraw.EnemyMarker(this, at);
            }
        }

        // Time left: a bar under the group that drains from both ends.
        var fraction = slot.Window > 0f ? Mathf.Clamp(slot.Left / slot.Window, 0f, 1f) : 0f;
        var centre = new Vector2((left + right) / 2f, low + 30f);
        DrawRect(new Rect2(centre.X - 42f, centre.Y - 5f, 84f, 10f), MapDraw.Panel);
        DrawRect(new Rect2(centre.X - (40f * fraction), centre.Y - 3f, 80f * fraction, 6f), Palette.CloudWhite);
    }
}

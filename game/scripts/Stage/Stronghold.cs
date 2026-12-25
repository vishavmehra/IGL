using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Game.Views;

namespace IGL.Game.Stage;

/// <summary>The miniature: nine islands, their bridges and the fall-back deck, built once from code.</summary>
internal sealed partial class Stronghold : Node3D
{
    // Deck heights by ZoneId: the tower stands high, the vent is a trench.
    private static readonly float[] Heights = { 0.06f, 0.24f, 0.13f, 0.02f, 0.46f, 0.18f, 0.06f, 0.13f, -0.08f };

    public static readonly Vector2[] Spawn =
    {
        new(820, 936), new(1100, 936), new(1145, 992), new(1100, 1048), new(820, 1048), new(775, 992),
    };

    private readonly record struct Link(Vector2 A, Vector2 B, float Ha, float Hb, float T0, float T1);

    private readonly List<Link> _links = new();
    private readonly List<Vector3> _lampsAt = new();
    private readonly List<ShaderMaterial> _materials = new();
    private MeshKit _stone = null!;
    private MeshKit _prop = null!;
    private MeshKit _lamp = null!;

    public Stronghold(ArenaGraph arena)
    {
        for (var i = 0; i < 9; i++)
        {
            var a = ArenaLayout.ToGodot(arena.Center((ZoneId)i));
            foreach (var other in arena.Neighbours((ZoneId)i))
            {
                if ((int)other > i)
                {
                    AddLink(a, ArenaLayout.ToGodot(arena.Center(other)), i, (int)other);
                }
            }
        }

        var spawn = ArenaLayout.ToGodot(arena.DefenderSpawn);
        foreach (var zone in new[] { ZoneId.A_SITE, ZoneId.MID, ZoneId.B_SITE })
        {
            AddLink(spawn, ArenaLayout.ToGodot(arena.Center(zone)), -1, (int)zone);
        }
    }

    public static float ZoneHeight(ZoneId zone) => Heights[(int)zone];

    /// <summary>Deck height under a plane point: a zone's own, or the slope of the bridge it is on.</summary>
    public float HeightAt(Vector2 plane)
    {
        for (var i = 0; i < 9; i++)
        {
            if (Geometry2D.IsPointInPolygon(plane, ArenaLayout.Zones[i].Outline))
            {
                return Heights[i];
            }
        }

        var height = 0f;
        var best = float.MaxValue;
        foreach (var link in _links)
        {
            var t = Along(link.A, link.B, plane);
            var distance = plane.DistanceSquaredTo(link.A.Lerp(link.B, t));
            if (distance < best)
            {
                best = distance;
                height = Mathf.Lerp(link.Ha, link.Hb, Mathf.Clamp((t - link.T0) / Mathf.Max(0.01f, link.T1 - link.T0), 0f, 1f));
            }
        }

        return height;
    }

    public override void _Ready()
    {
        _stone = new MeshKit();
        _prop = new MeshKit();
        _lamp = new MeshKit();
        for (var i = 0; i < 9; i++)
        {
            Island((ZoneId)i, World(ArenaLayout.Zones[i].Outline), Heights[i]);
        }

        Island(null, World(Spawn), 0f);
        foreach (var link in _links)
        {
            Bridge(link);
        }

        Dress();
        var shader = GD.Load<Shader>("res://art/shaders/stone.gdshader");
        Add(_stone, Material(shader, 1f, 0.9f, 0f));
        Add(_prop, Material(shader, 0f, 0.66f, 0f));
        Add(_lamp, Material(shader, 0f, 0.5f, 4.2f));
        foreach (var material in _materials)
        {
            material.SetShaderParameter("lamps", _lampsAt.ToArray());
            material.SetShaderParameter("lamp_count", _lampsAt.Count);
        }
        _stone = _prop = _lamp = null!;
    }

    private static ShaderMaterial Material(Shader shader, float paving, float roughness, float glow)
    {
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("paving", paving);
        material.SetShaderParameter("roughness", roughness);
        material.SetShaderParameter("glow", glow);
        return material;
    }

    private void Add(MeshKit kit, ShaderMaterial material)
    {
        _materials.Add(material);
        AddChild(new MeshInstance3D { Mesh = kit.Commit(material) });
    }

    private static readonly StringName FocusName = "focus";
    private static readonly StringName FocusA = "focus_a";
    private static readonly StringName FocusB = "focus_b";

    /// <summary>Keeps two places lit and lets the rest of the table fall back by <paramref name="amount"/>.</summary>
    public void Focus(Vector3 a, Vector3 b, float amount)
    {
        foreach (var material in _materials)
        {
            material.SetShaderParameter(FocusName, amount);
            material.SetShaderParameter(FocusA, a);
            material.SetShaderParameter(FocusB, b);
        }
    }

    private void AddLink(Vector2 a, Vector2 b, int from, int to)
    {
        // Where the straight walk leaves the first deck and reaches the second.
        var start = from < 0 ? Spawn : ArenaLayout.Zones[from].Outline;
        var end = ArenaLayout.Zones[to].Outline;
        float t0 = 0f, t1 = 1f;
        for (var i = 0; i <= 100; i++)
        {
            var p = a.Lerp(b, i / 100f);
            if (Geometry2D.IsPointInPolygon(p, start))
            {
                t0 = i / 100f;
            }

            if (t1 >= 1f && Geometry2D.IsPointInPolygon(p, end))
            {
                t1 = i / 100f;
            }
        }

        _links.Add(new Link(a, b, from < 0 ? 0f : Heights[from], Heights[to], t0, Math.Max(t0, t1)));
    }

    private static float Along(Vector2 a, Vector2 b, Vector2 p)
    {
        var ab = b - a;
        return Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0f, 1f);
    }

    private static Vector2[] World(Vector2[] plane)
    {
        var points = new Vector2[plane.Length];
        for (var i = 0; i < plane.Length; i++)
        {
            points[i] = new Vector2((plane[i].X - 960f) / 100f, (plane[i].Y - 540f) / 100f);
        }

        return points;
    }

    private void Island(ZoneId? zone, Vector2[] outline, float height)
    {
        var cap = zone switch
        {
            ZoneId.A_SITE or ZoneId.B_SITE => new Color("99928a"),
            ZoneId.MID => new Color("85858e"),
            ZoneId.TOWER => new Color("8b8a93"),
            ZoneId.VENT => new Color("4f566e"),
            null => new Color("6e7690"),
            _ => new Color("7d7f8c"),
        };
        var rock = new Color("5a5468");
        var deck = MeshKit.Inset(outline, 0.03f);
        _stone.Slab(deck, height - 0.22f, height, 0.05f, cap, cap.Darkened(0.28f));

        // A proud cornice course under the deck, then the cliff tapering away into the dusk.
        _stone.Slab(MeshKit.Inset(outline, -0.015f), height - 0.34f, height - 0.21f, 0.035f, cap.Darkened(0.2f), rock);
        var ring = Ragged(MeshKit.Inset(outline, 0.05f));
        var top = height - 0.33f;
        var centre = MeshKit.Centre(ring);
        var seed = (int)(zone ?? (ZoneId)9) + 1;
        float[] shrink = { 0.02f, 0.14f, 0.34f, 0.62f, 0.88f };
        float[] drop = { 0.32f, 0.45f, 0.6f, 0.7f, 0.8f };
        for (var level = 0; level < shrink.Length; level++)
        {
            var next = new Vector2[ring.Length];
            for (var i = 0; i < ring.Length; i++)
            {
                var jitter = Mathf.PosMod(Mathf.Sin((i * 12.9898f) + (level * 78.233f) + (seed * 37.7f)) * 43758.5f, 1f);
                var from = MeshKit.Centre(outline);
                next[i] = from + ((ring[i] - centre) * (1f - shrink[level]) * (0.84f + (jitter * 0.24f)));
            }

            _stone.Band(ring, top, next, top - drop[level], rock.Darkened(level % 2 == 0 ? 0.05f : 0.22f));
            (ring, top, centre) = (next, top - drop[level], MeshKit.Centre(next));
        }

        Teeth(outline, height, seed, rock);
        Parapet(zone, outline, height);
    }

    // Hanging crags of different lengths, so no underside reads as a plain cone.
    private void Teeth(Vector2[] outline, float height, int seed, Color rock)
    {
        var centre = MeshKit.Centre(outline);
        for (var i = 0; i < outline.Length * 2; i++)
        {
            var r = Mathf.PosMod(Mathf.Sin((i * 91.7f) + (seed * 13.1f)) * 4375.85f, 1f);
            var r2 = Mathf.PosMod(Mathf.Sin((i * 27.3f) + (seed * 71.9f)) * 2113.21f, 1f);
            var edge = outline[(i / 2) % outline.Length].Lerp(outline[((i / 2) + 1) % outline.Length], 0.25f + (r * 0.5f));
            var at = centre.Lerp(edge, 0.55f + (r2 * 0.4f));
            var top = height - 0.3f;
            var long_ = 0.35f + (r2 * 0.85f);
            _stone.Lathe(new Vector3(at.X, top - long_, at.Y), new[] { new Vector2(0, 0), new Vector2(0.13f + (r * 0.14f), long_ * 0.6f), new Vector2(0.24f + (r * 0.2f), long_) },
                5, rock.Darkened(r * 0.2f), r * 6f);
        }
    }

    private static Vector2[] Ragged(Vector2[] outline)
    {
        var points = new List<Vector2>();
        for (var i = 0; i < outline.Length; i++)
        {
            var a = outline[i];
            var b = outline[(i + 1) % outline.Length];
            var parts = Math.Max(1, (int)(a.DistanceTo(b) / 0.42f));
            for (var k = 0; k < parts; k++)
            {
                points.Add(a.Lerp(b, k / (float)parts));
            }
        }

        return points.ToArray();
    }

    // Low merlons round each deck, open wherever a bridge arrives. Low enough never to hide a figure.
    private void Parapet(ZoneId? zone, Vector2[] outline, float height)
    {
        var rim = MeshKit.Inset(outline, 0.09f);
        var colour = zone is null ? new Color("6e7488") : new Color("9d978f");
        var tall = zone is ZoneId.A_SITE or ZoneId.B_SITE ? 0.19f : 0.13f;
        for (var i = 0; i < rim.Length; i++)
        {
            var a = rim[i];
            var b = rim[(i + 1) % rim.Length];
            var yaw = (b - a).Angle();
            var parts = Math.Max(1, Mathf.RoundToInt(a.DistanceTo(b) / 0.2f));
            var length = a.DistanceTo(b) / parts;
            for (var k = 0; k < parts; k++)
            {
                var at = a.Lerp(b, (k + 0.5f) / parts);
                if (!NearBridge(at))
                {
                    // A low kerb, broken here and there where time has taken a stone.
                    var worn = Mathf.PosMod(Mathf.Sin((i * 41.3f) + (k * 17.9f) + (height * 99f)) * 911.7f, 1f);
                    if (worn > 0.08f)
                    {
                        _prop.Box(new Vector3(at.X, height + 0.035f, at.Y), new Vector3(length * 1.02f, 0.06f + (worn * 0.02f), 0.085f), colour.Darkened(worn * 0.18f), yaw);
                    }
                }
            }

            if (!NearBridge(a))
            {
                _prop.Box(new Vector3(a.X, height + (tall / 2f) + 0.02f, a.Y), new Vector3(0.17f, tall + 0.04f, 0.17f), colour, yaw);
                _prop.Box(new Vector3(a.X, height + tall + 0.065f, a.Y), new Vector3(0.21f, 0.04f, 0.21f), colour.Darkened(0.15f), yaw);
            }
        }
    }

    private bool NearBridge(Vector2 world)
    {
        var plane = (world * 100f) + new Vector2(960, 540);
        foreach (var link in _links)
        {
            if (plane.DistanceTo(Geometry2D.GetClosestPointToSegment(plane, link.A, link.B)) < 42f)
            {
                return true;
            }
        }

        return false;
    }

    private void Bridge(Link link)
    {
        var a = link.A.Lerp(link.B, Math.Max(0f, link.T0 - 0.01f));
        var b = link.A.Lerp(link.B, Math.Min(1f, link.T1 + 0.01f));
        if (a.DistanceTo(b) < 8f)
        {
            return;
        }

        var wa = World(new[] { a })[0];
        var wb = World(new[] { b })[0];
        var dir = (wb - wa).Normalized();
        var side = new Vector2(-dir.Y, dir.X) * 0.25f;
        var from = new Vector3(wa.X, link.Ha - 0.012f, wa.Y);
        var to = new Vector3(wb.X, link.Hb - 0.012f, wb.Y);
        var s = new Vector3(side.X, 0, side.Y);
        var down = new Vector3(0, -0.14f, 0);
        var deck = new Color("7f7d8a");
        _stone.Quad(from - s, to - s, to + s, from + s, Vector3.Up, deck);
        _stone.Quad(from - s, to - s, to - s + down, from - s + down, -s, deck.Darkened(0.35f));
        _stone.Quad(from + s, to + s, to + s + down, from + s + down, s, deck.Darkened(0.35f));

        var run = to - from;
        var lengthWise = run.Length();
        var turn = Mathf.Atan2(run.Z, run.X);
        foreach (var edge in new[] { s * 0.88f, -s * 0.88f })
        {
            var stones = Math.Max(1, (int)(lengthWise / 0.24f));
            for (var i = 0; i < stones; i++)
            {
                var p = from.Lerp(to, (i + 0.5f) / stones);
                _prop.Box(p + edge + new Vector3(0, 0.03f, 0), new Vector3(lengthWise / stones * 0.9f, 0.055f, 0.07f), new Color("9d978f").Darkened(i % 3 * 0.07f), turn);
            }

            foreach (var end in new[] { from, to })
            {
                _prop.Box(end + edge + new Vector3(0, 0.09f, 0), new Vector3(0.11f, 0.18f, 0.11f), new Color("a8a096"), turn);
            }
        }

        // Piers dropping into the cloud under longer spans.
        var piers = (int)(wa.DistanceTo(wb) / 1.3f);
        for (var i = 1; i <= piers; i++)
        {
            var p = from.Lerp(to, i / (piers + 1f));
            _stone.Box(p + new Vector3(0, -1.1f, 0), new Vector3(0.2f, 2.0f, 0.2f), new Color("5c6078"));
        }
    }
}

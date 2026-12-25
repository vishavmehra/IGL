using Godot;
using IGL.Core.Squad;

namespace IGL.Game.Stage;

/// <summary>
/// The painted game pieces. Each teammate has its own silhouette; enemies are spiked and
/// three-sided, friendly decoys a hollow ring, so no meaning rests on colour.
/// </summary>
internal static class Pieces
{
    private static readonly Color Ink = new("1a2038");
    private static readonly Color Azure = new("1f8cf0");
    private static readonly Color Crimson = new("e8212f");
    private static readonly Color Ivory = new("ece6da");

    public static Node3D Teammate(BotId bot, Shader shader)
    {
        var kit = new MeshKit();
        var blue = Azure;
        Plinth(kit, blue);
        switch (bot)
        {
            case BotId.Nova: // a slender spire crowned by a four-point star
                kit.Lathe(Vector3.Zero, P(0.19f, 0.1f, 0.13f, 0.2f, 0.065f, 0.5f, 0.11f, 0.56f, 0.05f, 0.62f), 16, blue);
                Gem(kit, new Vector3(0, 0.85f, 0), 0.12f, 0.27f, Ivory, 4);
                for (var i = 0; i < 4; i++)
                {
                    var d = new Vector3(Mathf.Cos(i * Mathf.Pi / 2f), 0, Mathf.Sin(i * Mathf.Pi / 2f));
                    Spike(kit, new Vector3(0, 0.85f, 0), d * 0.34f, 0.11f, Ivory);
                }

                break;
            case BotId.Rook: // square, broad and crenellated
                const float quarter = Mathf.Pi / 4f;
                kit.Lathe(Vector3.Zero, P(0.27f, 0.1f, 0.25f, 0.16f, 0.21f, 0.52f, 0.29f, 0.58f, 0.29f, 0.66f, 0f, 0.66f), 4, blue, quarter);
                kit.Lathe(Vector3.Zero, P(0.235f, 0.36f, 0.23f, 0.43f), 4, Ivory, quarter);
                foreach (var x in new[] { -0.135f, 0.135f })
                {
                    foreach (var z in new[] { -0.135f, 0.135f })
                    {
                        kit.Box(new Vector3(x, 0.73f, z), new Vector3(0.12f, 0.15f, 0.12f), Ivory);
                    }
                }

                break;
            case BotId.Echo: // a bell carrying an upright ring, like a broadcast
                kit.Lathe(Vector3.Zero, P(0.23f, 0.1f, 0.2f, 0.22f, 0.08f, 0.38f, 0.07f, 0.44f), 16, blue);
                Torus(kit, new Vector3(0, 0.68f, 0), Vector3.Right, Vector3.Up, 0.2f, 0.055f, Ivory);
                Gem(kit, new Vector3(0, 0.68f, 0), 0.085f, 0.085f, blue, 8);
                break;
            default: // Vale: a blade with swept wings
                kit.Lathe(Vector3.Zero, P(0.2f, 0.1f, 0.14f, 0.3f, 0f, 0.98f), 6, blue);
                kit.Lathe(Vector3.Zero, P(0.165f, 0.24f, 0.145f, 0.31f), 6, Ivory);
                foreach (var s in new[] { -1f, 1f })
                {
                    var root = new Vector3(s * 0.08f, 0.3f, 0);
                    var tip = new Vector3(s * 0.4f, 0.78f, -0.04f);
                    var mid = new Vector3(s * 0.09f, 0.56f, 0);
                    Fin(kit, root, tip, mid, 0.05f, Ivory);
                }

                break;
        }

        return Node(kit, shader, 0.12f);
    }

    public static Node3D Enemy(Shader shader)
    {
        var kit = new MeshKit();
        var red = Crimson;
        kit.Lathe(Vector3.Zero, P(0.26f, 0f, 0.28f, 0.07f, 0.2f, 0.09f), 3, Ink, Mathf.Pi / 2f);
        // Wide shoulders on a narrow waist, under a horned head.
        kit.Lathe(Vector3.Zero, P(0.17f, 0.09f, 0.1f, 0.24f, 0.29f, 0.54f, 0.13f, 0.62f), 3, red, Mathf.Pi / 2f);
        Gem(kit, new Vector3(0, 0.73f, 0), 0.14f, 0.15f, red.Darkened(0.12f), 4);
        foreach (var s in new[] { -1f, 1f })
        {
            Fin(kit, new Vector3(s * 0.05f, 0.76f, 0), new Vector3(s * 0.3f, 1.06f, 0), new Vector3(s * 0.14f, 0.72f, 0), 0.07f, red.Lightened(0.08f));
            Spike(kit, new Vector3(s * 0.2f, 0.5f, 0.06f), new Vector3(s * 0.18f, 0.2f, 0), 0.07f, red.Darkened(0.2f));
        }

        kit.Box(new Vector3(0, 0.74f, 0.13f), new Vector3(0.16f, 0.035f, 0.03f), new Color("fff0d8"));
        return Node(kit, shader, 0.3f);
    }

    public static Node3D Decoy(Shader shader)
    {
        var kit = new MeshKit();
        var blue = Azure;
        kit.Lathe(Vector3.Zero, P(0.28f, 0f, 0.27f, 0.08f, 0.18f, 0.17f, 0f, 0.2f), 20, blue);
        Torus(kit, new Vector3(0, 0.55f, 0), Vector3.Right, Vector3.Up, 0.25f, 0.085f, blue);
        Torus(kit, new Vector3(0, 0.55f, 0), Vector3.Right, Vector3.Up, 0.135f, 0.025f, Ivory);
        return Node(kit, shader, 0.3f);
    }

    public static ArrayMesh Shard(float size)
    {
        var kit = new MeshKit();
        Gem(kit, Vector3.Zero, size, size * 1.6f, Colors.White, 4);
        return kit.Commit(new StandardMaterial3D());
    }

    private static void Plinth(MeshKit kit, Color colour)
    {
        kit.Lathe(Vector3.Zero, P(0.3f, 0f, 0.31f, 0.045f, 0.27f, 0.07f), 24, Ink);
        kit.Lathe(Vector3.Zero, P(0.27f, 0.07f, 0.245f, 0.105f, 0f, 0.105f), 24, colour.Darkened(0.25f));
    }

    private static Vector2[] P(params float[] radiusHeight)
    {
        var points = new Vector2[radiusHeight.Length / 2];
        for (var i = 0; i < points.Length; i++)
        {
            points[i] = new Vector2(radiusHeight[2 * i], radiusHeight[(2 * i) + 1]);
        }

        return points;
    }

    private static void Gem(MeshKit kit, Vector3 centre, float radius, float half, Color colour, int sides) =>
        kit.Lathe(centre, P(0f, -half, radius, 0f, 0f, half), sides, colour, Mathf.Pi / 2f);

    private static void Spike(MeshKit kit, Vector3 root, Vector3 reach, float thickness, Color colour)
    {
        var dir = reach.Normalized();
        var a = dir.Cross(Vector3.Forward).Normalized() * (thickness / 2f);
        var b = dir.Cross(a).Normalized() * (thickness / 2f);
        var tip = root + reach;
        Vector3[] ring = { root + a, root + b, root - a, root - b };
        for (var i = 0; i < 4; i++)
        {
            var p = ring[i];
            var q = ring[(i + 1) % 4];
            var n = (q - p).Cross(tip - p).Normalized();
            if (n.Dot(((p + q) / 2f) - root) < 0f)
            {
                n = -n;
            }

            kit.Tri(p, q, tip, n, n, n, colour);
        }
    }

    // A thick triangle: wings and horns.
    private static void Fin(MeshKit kit, Vector3 root, Vector3 tip, Vector3 mid, float thickness, Color colour)
    {
        var t = new Vector3(0, 0, thickness / 2f);
        kit.Tri(root + t, tip, mid + t, Vector3.Back, Vector3.Back, Vector3.Back, colour);
        kit.Tri(root - t, tip, mid - t, Vector3.Forward, Vector3.Forward, Vector3.Forward, colour);
        var inside = (root + tip + mid) / 3f;
        foreach (var (p, q) in new[] { (root, tip), (tip, mid), (mid, root) })
        {
            var away = ((p + q) / 2f) - inside;
            var pa = p == tip ? p : p + t;
            var pb = p == tip ? p : p - t;
            var qa = q == tip ? q : q + t;
            var qb = q == tip ? q : q - t;
            kit.Quad(pa, qa, qb, pb, away, colour.Darkened(0.2f));
        }
    }

    private static void Torus(MeshKit kit, Vector3 centre, Vector3 u, Vector3 v, float radius, float tube, Color colour)
    {
        const int around = 28;
        const int across = 10;
        var w = u.Cross(v);
        for (var i = 0; i < around; i++)
        {
            for (var k = 0; k < across; k++)
            {
                var (p0, n0) = Point(i, k);
                var (p1, n1) = Point(i + 1, k);
                var (p2, n2) = Point(i + 1, k + 1);
                var (p3, n3) = Point(i, k + 1);
                kit.Tri(p0, p1, p2, n0, n1, n2, colour);
                kit.Tri(p0, p2, p3, n0, n2, n3, colour);
            }
        }

        (Vector3, Vector3) Point(int i, int k)
        {
            var a = i * Mathf.Tau / around;
            var b = k * Mathf.Tau / across;
            var ring = (u * Mathf.Cos(a)) + (v * Mathf.Sin(a));
            var n = (ring * Mathf.Cos(b)) + (w * Mathf.Sin(b));
            return (centre + (ring * radius) + (n * tube), n);
        }
    }

    private static Node3D Node(MeshKit kit, Shader shader, float glow)
    {
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("paving", 0f);
        material.SetShaderParameter("roughness", 0.38f);
        material.SetShaderParameter("rim", 0.55f);
        material.SetShaderParameter("mottle", 0.3f);
        material.SetShaderParameter("glow", glow);
        var root = new Node3D { Visible = false };
        root.AddChild(new MeshInstance3D { Mesh = kit.Commit(material) });
        return root;
    }
}

using Godot;
using IGL.Core.Arena;

namespace IGL.Game.Stage;

/// <summary>What makes each place its own: landing pads, the tower, the garden, the vent, props.</summary>
internal sealed partial class Stronghold
{
    private static readonly Color Paint = new("d9d2c4");
    private static readonly Color Wood = new("8a6a4c");
    private static readonly Color Metal = new("6b7490");
    private static readonly Color Lamp = new("ffc98a");

    private static Vector3 At(float px, float py, float height) => SkyStage.To3D(new Vector2(px, py), height);

    private static float H(ZoneId zone) => Heights[(int)zone];

    private void Dress()
    {
        Pad(380, 718, H(ZoneId.A_SITE), letterB: false);
        Pad(1540, 718, H(ZoneId.B_SITE), letterB: true);
        foreach (var x in new[] { 236f, 524f })
        {
            LampPost(x, 612, H(ZoneId.A_SITE), 0.5f);
            LampPost(x, 824, H(ZoneId.A_SITE), 0.5f);
        }

        foreach (var x in new[] { 1406f, 1688f })
        {
            LampPost(x, 612, H(ZoneId.B_SITE), 0.5f);
            LampPost(x, 824, H(ZoneId.B_SITE), 0.5f);
        }

        Crates(262, 650, H(ZoneId.A_SITE));
        Crates(1660, 804, H(ZoneId.B_SITE));
        Barrel(498, 808, H(ZoneId.A_SITE));
        Barrel(1420, 648, H(ZoneId.B_SITE));

        Tower();
        Garden();
        Vent();

        // Mid: a compass ring worn into the plaza.
        Ring(At(960, 562, H(ZoneId.MID) + 0.004f), 0.86f, 0.92f, Paint.Darkened(0.12f));
        Ring(At(960, 562, H(ZoneId.MID) + 0.004f), 0.34f, 0.38f, Paint.Darkened(0.2f));
        for (var i = 0; i < 8; i++)
        {
            var yaw = i * Mathf.Pi / 4f;
            var out3 = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            _prop.Box(At(960, 562, H(ZoneId.MID)) + (out3 * 0.62f), new Vector3(0.42f, 0.008f, 0.03f), Paint.Darkened(0.2f), yaw);
        }

        foreach (var (x, y) in new[] { (868f, 420f), (1052f, 420f), (868f, 682f), (1052f, 682f) })
        {
            LampPost(x, y, H(ZoneId.MID), 0.36f);
        }

        // A short: a stair down towards the site.
        for (var i = 0; i < 4; i++)
        {
            _prop.Box(At(507, 578 - (i * 13), H(ZoneId.A_SHORT) + 0.012f), new Vector3(0.95f - (i * 0.02f), 0.03f, 0.07f), new Color("b2a898"));
        }

        Barrel(672, 378, H(ZoneId.A_SHORT));
        Crates(468, 566, H(ZoneId.A_SHORT));

        // The long lanes: columns along the outer side, a worn centre stripe.
        for (var y = 140; y <= 520; y += 76)
        {
            Column(255, y, H(ZoneId.A_LONG));
            Column(1665, y, H(ZoneId.B_MAIN));
        }

        for (var y = 200; y <= 500; y += 46)
        {
            _prop.Box(At(330, y, H(ZoneId.A_LONG) + 0.003f), new Vector3(0.05f, 0.006f, 0.22f), Paint.Darkened(0.3f));
            _prop.Box(At(1590, y, H(ZoneId.B_MAIN) + 0.003f), new Vector3(0.05f, 0.006f, 0.22f), Paint.Darkened(0.3f));
        }

        foreach (var y in new[] { 178, 330 })
        {
            Banner(246, y, H(ZoneId.A_LONG), new Color("b8743c"));
            Banner(1674, y + 76, H(ZoneId.B_MAIN), new Color("3f7f86"));
        }

        Crates(392, 505, H(ZoneId.A_LONG));
        Crates(1528, 505, H(ZoneId.B_MAIN));

        // Fall back: a blue-edged deck with chevrons pointing home.
        for (var i = 0; i < 2; i++)
        {
            var z = 962 + (i * 30);
            Stroke(At(930, z + 18, 0), At(960, z, 0), 0.05f, new Color("7ea6d8"));
            Stroke(At(960, z, 0), At(990, z + 18, 0), 0.05f, new Color("7ea6d8"));
        }

        LampPost(800, 992, 0, 0.34f);
        LampPost(1120, 992, 0, 0.34f);
    }

    private void Banner(float px, float py, float height, Color cloth)
    {
        var at = At(px, py, height);
        _prop.Lathe(at, new[] { new Vector2(0.035f, 0), new Vector2(0.025f, 0.86f), new Vector2(0.05f, 0.9f), new Vector2(0, 0.94f) }, 8, Metal);
        _prop.Box(at + new Vector3(0, 0.82f, 0.16f), new Vector3(0.04f, 0.03f, 0.36f), Metal);
        _prop.Box(at + new Vector3(0, 0.6f, 0.17f), new Vector3(0.025f, 0.4f, 0.28f), cloth);
        _prop.Box(at + new Vector3(0, 0.36f, 0.09f), new Vector3(0.025f, 0.1f, 0.12f), cloth);
        _prop.Box(at + new Vector3(0, 0.36f, 0.25f), new Vector3(0.025f, 0.1f, 0.12f), cloth);
    }

    private void Ring(Vector3 at, float inner, float outer, Color colour) =>
        _prop.Lathe(at, new[] { new Vector2(outer, 0), new Vector2(inner, 0.001f) }, 48, colour);

    private void Stroke(Vector3 a, Vector3 b, float width, Color colour)
    {
        var d = b - a;
        _prop.Box(((a + b) / 2f) + new Vector3(0, 0.008f, 0), new Vector3(d.Length() + (width * 0.6f), 0.012f, width), colour, Mathf.Atan2(d.Z, d.X));
    }

    private void Pad(float px, float py, float height, bool letterB)
    {
        var c = At(px, py, height + 0.004f);
        Ring(c, 1.02f, 1.12f, Paint);
        var front = At(px, py + 78, height + 0.004f);
        Ring(c, 0.82f, 0.85f, Paint.Darkened(0.25f));
        for (var i = 0; i < 4; i++)
        {
            var yaw = (i * Mathf.Pi / 2f) + (Mathf.Pi / 4f);
            var d = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            Stroke(c + (d * 1.16f), c + (d * 1.42f), 0.09f, Paint);
        }

        // The letter lies flat, top towards the far side.
        Vector3 P(float x, float z) => front + (new Vector3(x, 0, z) * 0.82f);
        var ink = Paint;
        if (!letterB)
        {
            Stroke(P(-0.42f, 0.55f), P(0, -0.6f), 0.15f, ink);
            Stroke(P(0.42f, 0.55f), P(0, -0.6f), 0.15f, ink);
            Stroke(P(-0.24f, 0.15f), P(0.24f, 0.15f), 0.13f, ink);
            return;
        }

        Vector2[] outline =
        {
            new(-0.32f, 0.55f), new(-0.32f, -0.57f), new(0.18f, -0.57f), new(0.36f, -0.4f), new(0.36f, -0.2f),
            new(0.18f, -0.04f), new(-0.32f, -0.04f), new(0.22f, -0.04f), new(0.42f, 0.14f), new(0.42f, 0.38f),
            new(0.22f, 0.55f), new(-0.32f, 0.55f),
        };
        for (var i = 1; i < outline.Length; i++)
        {
            Stroke(P(outline[i - 1].X, outline[i - 1].Y), P(outline[i].X, outline[i].Y), 0.14f, ink);
        }
    }

    private void LampPost(float px, float py, float height, float tall)
    {
        var at = At(px, py, height);
        _lampsAt.Add(at + new Vector3(0, tall, 0));
        _prop.Lathe(at, new[] { new Vector2(0.075f, 0), new Vector2(0.05f, 0.07f), new Vector2(0.028f, 0.09f), new Vector2(0.024f, tall) }, 8, Metal);
        _lamp.Lathe(at + new Vector3(0, tall, 0), new[] { new Vector2(0.02f, 0), new Vector2(0.058f, 0.05f), new Vector2(0.045f, 0.11f), new Vector2(0, 0.12f) }, 6, Lamp);
        _prop.Lathe(at + new Vector3(0, tall + 0.11f, 0), new[] { new Vector2(0.075f, 0), new Vector2(0, 0.07f) }, 6, Metal);
    }

    private void Crates(float px, float py, float height)
    {
        _prop.Box(At(px, py, height + 0.11f), new Vector3(0.24f, 0.22f, 0.24f), Wood, 0.2f);
        _prop.Box(At(px + 26, py + 6, height + 0.08f), new Vector3(0.18f, 0.16f, 0.18f), Wood.Darkened(0.14f), -0.35f);
        _prop.Box(At(px + 2, py - 2, height + 0.29f), new Vector3(0.16f, 0.14f, 0.16f), Wood.Lightened(0.08f), -0.1f);
    }

    private void Barrel(float px, float py, float height) =>
        _prop.Lathe(At(px, py, height), new[] { new Vector2(0.09f, 0), new Vector2(0.12f, 0.13f), new Vector2(0.09f, 0.27f), new Vector2(0, 0.27f) }, 12, new Color("5f7a74"));

    private void Column(float px, float py, float height)
    {
        var at = At(px, py, height);
        _prop.Lathe(at, new[] { new Vector2(0.11f, 0), new Vector2(0.11f, 0.06f), new Vector2(0.065f, 0.08f), new Vector2(0.055f, 0.34f), new Vector2(0.1f, 0.37f), new Vector2(0.1f, 0.42f), new Vector2(0, 0.45f) }, 8, new Color("a8a196"));
    }

    private void Tower()
    {
        var h = H(ZoneId.TOWER);
        var at = At(960, 172, h);
        _stone.Lathe(at, new[] { new Vector2(0.5f, 0), new Vector2(0.42f, 0.14f), new Vector2(0.37f, 0.62f), new Vector2(0.48f, 0.68f), new Vector2(0.48f, 0.8f), new Vector2(0, 0.8f) }, 8, new Color("a39b95"), Mathf.Pi / 8f);
        for (var i = 0; i < 8; i++)
        {
            var yaw = i * Mathf.Pi / 4f;
            var d = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
            _prop.Box(at + (d * 0.42f) + new Vector3(0, 0.86f, 0), new Vector3(0.1f, 0.12f, 0.16f), new Color("aaa298"), yaw);
        }

        _prop.Lathe(at + new Vector3(0, 0.8f, 0), new[] { new Vector2(0.3f, 0), new Vector2(0.3f, 0.14f), new Vector2(0.4f, 0.16f), new Vector2(0, 0.56f) }, 8, new Color("41607f"), Mathf.Pi / 8f);
        _prop.Lathe(at + new Vector3(0, 1.34f, 0), new[] { new Vector2(0.015f, 0), new Vector2(0.015f, 0.26f), new Vector2(0, 0.28f) }, 6, Metal);
        foreach (var x in new[] { -0.15f, 0.15f })
        {
            _lamp.Box(at + new Vector3(x, 0.46f, 0.39f), new Vector3(0.08f, 0.17f, 0.03f), Lamp.Darkened(0.1f));
        }

        _prop.Box(at + new Vector3(0, 0.17f, 0.42f), new Vector3(0.2f, 0.34f, 0.05f), Wood.Darkened(0.3f));
        foreach (var x in new[] { 876f, 1044f })
        {
            LampPost(x, 334, h, 0.32f);
        }
    }

    private void Garden()
    {
        var h = H(ZoneId.GARDEN);
        var lawn = MeshKit.Inset(World(Views.ArenaLayout.Zones[(int)ZoneId.GARDEN].Outline), 0.17f);
        _prop.Cap(lawn, h + 0.008f, new Color("47695a"));
        Ring(At(1290, 598, h + 0.014f), 0.5f, 0.66f, new Color("a39b8d"));
        foreach (var (x, y, s) in new[] { (1196f, 532f, 1f), (1366f, 502f, 0.85f), (1380f, 552f, 0.7f), (1194f, 656f, 0.9f), (1334f, 678f, 0.75f), (1232f, 500f, 0.62f) })
        {
            var at = At(x, y, h);
            _prop.Lathe(at, new[] { new Vector2(0.05f, 0), new Vector2(0.035f, 0.2f) }, 7, Wood.Darkened(0.2f));
            var leaf = new Color("3f6b5c");
            _prop.Lathe(at + new Vector3(0, 0.16f * s, 0), new[] { new Vector2(0.06f, 0), new Vector2(0.24f * s, 0.05f), new Vector2(0.06f, 0.32f * s) }, 7, leaf.Darkened(0.1f), x);
            _prop.Lathe(at + new Vector3(0, 0.38f * s, 0), new[] { new Vector2(0.05f, 0), new Vector2(0.18f * s, 0.04f), new Vector2(0, 0.36f * s) }, 7, leaf.Lightened(0.08f), y);
        }

        foreach (var (x, y) in new[] { (1222f, 682f), (1368f, 640f), (1178f, 570f), (1300f, 690f) })
        {
            _prop.Lathe(At(x, y, h), new[] { new Vector2(0.11f, 0), new Vector2(0.09f, 0.07f), new Vector2(0, 0.12f) }, 7, new Color("577d63"), x);
        }
    }

    private void Vent()
    {
        var h = H(ZoneId.VENT);
        for (var y = 428; y <= 636; y += 17)
        {
            _prop.Box(At(1761, y, h + 0.004f), new Vector3(0.52f, 0.008f, 0.055f), new Color("2c3146"));
        }

        // Duct hoops at both mouths, steel with a warm lamp on the crown.
        foreach (var y in new[] { 416f, 644f })
        {
            foreach (var x in new[] { 1728f, 1794f })
            {
                _prop.Box(At(x, y, h + 0.19f), new Vector3(0.08f, 0.38f, 0.12f), Metal);
            }

            _prop.Box(At(1761, y, h + 0.41f), new Vector3(0.76f, 0.09f, 0.14f), Metal.Lightened(0.1f));
            _lamp.Box(At(1761, y, h + 0.47f), new Vector3(0.14f, 0.04f, 0.06f), Lamp);
        }
    }
}

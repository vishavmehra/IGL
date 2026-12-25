using System;
using Godot;

namespace IGL.Game.Stage;

/// <summary>Accumulates coloured triangles into one mesh, so a whole set of props is one draw call.</summary>
internal sealed class MeshKit
{
    private readonly SurfaceTool _tool = new();

    public MeshKit() => _tool.Begin(Mesh.PrimitiveType.Triangles);

    public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Color colour)
    {
        // Godot's front faces are clockwise; order by the normal so callers need not care.
        if ((b - a).Cross(c - a).Dot(na + nb + nc) > 0f)
        {
            (b, c, nb, nc) = (c, b, nc, nb);
        }

        Vertex(a, na, colour);
        Vertex(b, nb, colour);
        Vertex(c, nc, colour);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color colour)
    {
        var n = (c - a).Cross(d - b).Normalized();
        if (n.Dot(outward) < 0f)
        {
            n = -n;
        }

        Tri(a, b, c, n, n, n, colour);
        Tri(a, c, d, n, n, n, colour);
    }

    /// <summary>A polygon (x,z) raised from <paramref name="bottom"/> to <paramref name="top"/> with a bevelled rim.</summary>
    public void Slab(Vector2[] outline, float bottom, float top, float bevel, Color cap, Color side)
    {
        var inner = Inset(outline, bevel);
        Cap(inner, top, cap);
        Band(inner, top, outline, top - bevel, cap.Lerp(side, 0.35f));
        Band(outline, top - bevel, outline, bottom, side);
    }

    public void Cap(Vector2[] outline, float y, Color colour)
    {
        var index = Geometry2D.TriangulatePolygon(outline);
        for (var i = 0; i + 2 < index.Length; i += 3)
        {
            Tri(Up(outline[index[i]], y), Up(outline[index[i + 1]], y), Up(outline[index[i + 2]], y),
                Vector3.Up, Vector3.Up, Vector3.Up, colour);
        }
    }

    /// <summary>The wall between two rings with the same number of corners.</summary>
    public void Band(Vector2[] upper, float upperY, Vector2[] lower, float lowerY, Color colour)
    {
        var centre = Centre(upper);
        for (var i = 0; i < upper.Length; i++)
        {
            var j = (i + 1) % upper.Length;
            var edge = upper[j] - upper[i];
            var out2 = new Vector2(edge.Y, -edge.X);
            if (out2.Dot((upper[i] + upper[j]) / 2f - centre) < 0f)
            {
                out2 = -out2;
            }

            Quad(Up(upper[i], upperY), Up(upper[j], upperY), Up(lower[j], lowerY), Up(lower[i], lowerY),
                new Vector3(out2.X, 0.001f, out2.Y), colour);
        }
    }

    public void Box(Vector3 centre, Vector3 size, Color colour, float yaw = 0f)
    {
        var half = new Vector2(size.X, size.Z) / 2f;
        var ring = new[]
        {
            new Vector2(-half.X, -half.Y), new Vector2(half.X, -half.Y),
            new Vector2(half.X, half.Y), new Vector2(-half.X, half.Y),
        };
        for (var i = 0; i < 4; i++)
        {
            ring[i] = ring[i].Rotated(yaw) + new Vector2(centre.X, centre.Z);
        }

        var bevel = Mathf.Min(0.03f, Mathf.Min(half.X, half.Y) * 0.4f);
        Slab(ring, centre.Y - (size.Y / 2f), centre.Y + (size.Y / 2f), bevel, colour, colour.Darkened(0.12f));
    }

    /// <summary>A surface of revolution: the profile is (radius, height) from the bottom up.</summary>
    public void Lathe(Vector3 at, Vector2[] profile, int segments, Color colour, float turn = 0f)
    {
        var smooth = segments > 8;
        for (var s = 0; s < segments; s++)
        {
            var a0 = turn + (s * Mathf.Tau / segments);
            var a1 = turn + ((s + 1) * Mathf.Tau / segments);
            var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
            var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            for (var i = 0; i + 1 < profile.Length; i++)
            {
                var (r0, y0) = (profile[i].X, profile[i].Y);
                var (r1, y1) = (profile[i + 1].X, profile[i + 1].Y);
                var slope = new Vector2(y1 - y0, r0 - r1).Normalized();
                var mid = ((d0 + d1) / 2f).Normalized();
                var n0 = (((smooth ? d0 : mid) * slope.X) + (Vector3.Up * slope.Y)).Normalized();
                var n1 = (((smooth ? d1 : mid) * slope.X) + (Vector3.Up * slope.Y)).Normalized();
                var a = at + (d0 * r0) + (Vector3.Up * y0);
                var b = at + (d1 * r0) + (Vector3.Up * y0);
                var c = at + (d1 * r1) + (Vector3.Up * y1);
                var d = at + (d0 * r1) + (Vector3.Up * y1);
                if (r0 > 0.001f)
                {
                    Tri(a, b, c, n0, n1, n1, colour);
                }

                if (r1 > 0.001f)
                {
                    Tri(a, c, d, n0, n1, n0, colour);
                }
            }
        }
    }

    public ArrayMesh Commit(Material material)
    {
        var mesh = _tool.Commit();
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }

    public static Vector2 Centre(Vector2[] outline)
    {
        var sum = Vector2.Zero;
        foreach (var p in outline)
        {
            sum += p;
        }

        return sum / outline.Length;
    }

    /// <summary>Moves every corner inwards by <paramref name="by"/> (mitred); negative grows.</summary>
    public static Vector2[] Inset(Vector2[] outline, float by)
    {
        var area = 0f;
        for (var i = 0; i < outline.Length; i++)
        {
            area += outline[i].Cross(outline[(i + 1) % outline.Length]);
        }

        var sign = area > 0f ? 1f : -1f;
        var result = new Vector2[outline.Length];
        for (var i = 0; i < outline.Length; i++)
        {
            var p = outline[i];
            var a = (p - outline[(i + outline.Length - 1) % outline.Length]).Normalized();
            var b = (outline[(i + 1) % outline.Length] - p).Normalized();
            var na = new Vector2(-a.Y, a.X) * sign;
            var nb = new Vector2(-b.Y, b.X) * sign;
            var miter = na + nb;
            result[i] = p + (miter * (by / Math.Max(0.3f, 1f + na.Dot(nb))));
        }

        return result;
    }

    private static Vector3 Up(Vector2 p, float y) => new(p.X, y, p.Y);

    private void Vertex(Vector3 p, Vector3 n, Color colour)
    {
        _tool.SetColor(colour);
        _tool.SetNormal(n);
        _tool.AddVertex(p);
    }
}

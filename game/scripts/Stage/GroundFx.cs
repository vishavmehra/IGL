using System;
using System.Collections.Generic;
using Godot;

namespace IGL.Game.Stage;

/// <summary>Makes the things painted on the ground: ribbons, rings and small bright solids. Views own them.</summary>
internal sealed partial class GroundFx : Node3D
{
    private readonly Stronghold _table;
    private readonly Shader _ribbon = GD.Load<Shader>("res://art/shaders/ribbon.gdshader");
    private readonly Shader _ring = GD.Load<Shader>("res://art/shaders/ring.gdshader");

    public GroundFx(Stronghold table) => _table = table;

    public Ribbon NewRibbon()
    {
        var ribbon = new Ribbon(_table, new ShaderMaterial { Shader = _ribbon, RenderPriority = 1 });
        AddChild(ribbon);
        return ribbon;
    }

    public Disc NewDisc()
    {
        var disc = new Disc(new ShaderMaterial { Shader = _ring, RenderPriority = 2 });
        AddChild(disc);
        return disc;
    }

    public MeshInstance3D NewSolid(Mesh mesh, Color colour)
    {
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = colour,
        };
        var solid = new MeshInstance3D
        {
            Mesh = mesh, MaterialOverride = material, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        AddChild(solid);
        return solid;
    }

    /// <summary>A strip lying on the table along a path given in plane points.</summary>
    internal sealed partial class Ribbon : MeshInstance3D
    {
        private static readonly StringName Colour = "colour";
        private static readonly StringName AlphaName = "alpha";
        private static readonly StringName FromName = "from_d";
        private static readonly StringName ToName = "to_d";
        private static readonly StringName DashName = "dash";
        private static readonly StringName March = "march";
        private static readonly StringName Tip = "tip";

        private readonly Stronghold _table;
        private readonly ShaderMaterial _material;
        private readonly ArrayMesh _mesh = new();

        public Ribbon(Stronghold table, ShaderMaterial material)
        {
            _table = table;
            _material = material;
            Mesh = _mesh;
            Visible = false;
            CastShadow = ShadowCastingSetting.Off;
        }

        /// <summary>Length in 3D units.</summary>
        public float Length { get; private set; }

        public void Lay(IReadOnlyList<Vector2> path, float width, float lift)
        {
            var points = new List<Vector3>();
            for (var i = 1; i < path.Count; i++)
            {
                var steps = Math.Max(1, (int)(path[i - 1].DistanceTo(path[i]) / 18f));
                for (var k = i == 1 ? 0 : 1; k <= steps; k++)
                {
                    var p = path[i - 1].Lerp(path[i], k / (float)steps);
                    points.Add(SkyStage.To3D(p, _table.HeightAt(p) + lift));
                }
            }

            _mesh.ClearSurfaces();
            Length = 0f;
            if (points.Count < 2)
            {
                return;
            }

            var vertices = new Vector3[points.Count * 2];
            var uvs = new Vector2[points.Count * 2];
            for (var i = 0; i < points.Count; i++)
            {
                var along = points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)];
                var side = new Vector3(-along.Z, 0, along.X).Normalized() * (width / 2f);
                Length += i == 0 ? 0f : points[i].DistanceTo(points[i - 1]);
                vertices[2 * i] = points[i] - side;
                vertices[(2 * i) + 1] = points[i] + side;
                uvs[2 * i] = new Vector2(Length, 0);
                uvs[(2 * i) + 1] = new Vector2(Length, 1);
            }

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
            _mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.TriangleStrip, arrays);
            _mesh.SurfaceSetMaterial(0, _material);
        }

        public void Style(Color colour, float dash = 0f, float march = 0f, float tip = 0f)
        {
            _material.SetShaderParameter(Colour, colour);
            _material.SetShaderParameter(DashName, dash);
            _material.SetShaderParameter(March, march);
            _material.SetShaderParameter(Tip, tip);
        }

        public void Show(float from, float to, float alpha)
        {
            _material.SetShaderParameter(FromName, from);
            _material.SetShaderParameter(ToName, to);
            _material.SetShaderParameter(AlphaName, alpha);
            Visible = alpha > 0f;
        }
    }

    /// <summary>A ring lying flat.</summary>
    internal sealed partial class Disc : MeshInstance3D
    {
        private static readonly StringName Colour = "colour";
        private static readonly StringName AlphaName = "alpha";
        private static readonly StringName Width = "width";
        private static readonly StringName Dashes = "dashes";
        private static readonly StringName Fill = "fill";

        private readonly ShaderMaterial _material;

        public Disc(ShaderMaterial material)
        {
            _material = material;
            Mesh = new PlaneMesh { Size = new Vector2(2, 2), Material = material };
            Visible = false;
            CastShadow = ShadowCastingSetting.Off;
        }

        public void Style(Color colour, float width, float dashes = 0f, float fill = 0f)
        {
            _material.SetShaderParameter(Colour, colour);
            _material.SetShaderParameter(Width, width);
            _material.SetShaderParameter(Dashes, dashes);
            _material.SetShaderParameter(Fill, fill);
        }

        public void Show(Vector3 at, float radius, float alpha)
        {
            Position = at;
            Scale = new Vector3(radius, 1f, radius);
            _material.SetShaderParameter(AlphaName, alpha);
            Visible = alpha > 0f;
        }
    }
}

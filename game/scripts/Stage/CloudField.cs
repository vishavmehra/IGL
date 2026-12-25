using Godot;
using IGL.Core.Arena;
using IGL.Game.Views;

namespace IGL.Game.Stage;

/// <summary>The cloud sea below the table and the fog of war over the zones where enemies appear.</summary>
internal sealed partial class CloudField : Node3D
{
    private static readonly StringName Part_ = "part";
    private static readonly StringName Tint = "tint";

    private readonly ShaderMaterial?[] _fog = new ShaderMaterial?[9];
    private readonly float[] _part = new float[9];
    private readonly float[] _wanted = new float[9];
    private readonly OmniLight3D[] _glow = new OmniLight3D[9];

    public CloudField(Stronghold table)
    {
        var sea = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/cloudsea.gdshader") };
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(160, 120), Material = sea },
            Position = new Vector3(0, -3.6f, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        FarIslands();
        var fog = GD.Load<Shader>("res://art/shaders/lanefog.gdshader");

        // Banks of cloud lapping at the cliffs: they give the drop its depth.
        (float X, float Z, float Y, float W, float D, float Density)[] banks =
        {
            (-9.5f, -1f, -0.9f, 8, 7, 0.75f), (9.8f, 1f, -1.0f, 8, 7, 0.65f), (-3f, 4.2f, -1.1f, 8, 5, 0.6f),
            (4f, 4.6f, -1.3f, 9, 5, 0.6f), (-3.4f, -2.8f, -1.2f, 6, 6, 0.65f), (3.6f, -2.6f, -1.1f, 6, 5, 0.6f),
            (-8f, 5f, -0.7f, 7, 5, 0.7f), (8.5f, -4.5f, -1.4f, 9, 6, 0.6f),
        };
        for (var i = 0; i < banks.Length; i++)
        {
            var b = banks[i];
            Sheet(fog, new Vector3(b.X, b.Y, b.Z), new Vector2(b.W, b.D), b.Density, i * 3.1f);
        }

        // Thin cloud over the outer lanes. It opens where a reveal shows.
        for (var i = 0; i < 9; i++)
        {
            var zone = (ZoneId)i;
            var outline = ArenaLayout.Zones[i].Outline;
            var box = new Rect2(outline[0], Vector2.Zero);
            foreach (var p in outline)
            {
                box = box.Expand(p);
            }

            var centre = SkyStage.To3D(box.GetCenter(), Stronghold.ZoneHeight(zone) + 0.2f);
            // Sites and mid stay clear: the fog of war lies over the outer lanes.
            var density = zone is ZoneId.A_SITE or ZoneId.B_SITE or ZoneId.MID ? 0.12f : 0.6f;
            // A lamp of the reveal's own colour, hung over the zone, lit only while it is open.
            _glow[i] = new OmniLight3D { OmniRange = 2.6f, LightEnergy = 0f, Visible = false, Position = centre + new Vector3(0, 1.1f, 0) };
            AddChild(_glow[i]);
            _fog[i] = Sheet(fog, centre, (box.Size / 100f) + new Vector2(0.5f, 0.4f), density, 40f + (i * 7.3f));
        }
    }

    // Silhouettes far out in the haze, so the table has somewhere to be.
    private void FarIslands()
    {
        (float X, float Y, float Z, float S)[] islands =
        {
            (-12.2f, -3.0f, -9.0f, 0.85f), (-10.2f, -3.3f, -10.4f, 0.4f), (-7.4f, -3.4f, -11.2f, 0.28f),
            (7.0f, -3.2f, -11.0f, 0.5f), (11.8f, -2.9f, -8.2f, 0.75f), (13.6f, -3.3f, -9.8f, 0.35f),
            (-13.4f, -3.0f, 3.6f, 0.6f), (13.8f, -3.1f, 3.9f, 0.65f),
        };
        var haze = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true, DisableFog = true,
        };
        var kit = new MeshKit();
        var seed = 0;
        foreach (var (x, y, z, s) in islands)
        {
            var at = new Vector3(x, y, z);
            // Darker than the air behind them, warmer towards the sun.
            var sunward = Mathf.Clamp(-(x + z) / 24f, 0f, 1f);
            var rock = new Color("2c2f5c").Lerp(new Color("5a3f66"), sunward);
            var crown = new Color("6c5f8c").Lerp(new Color("d08a72"), sunward);
            kit.Lathe(at, new[] { new Vector2(0.62f * s, -0.55f * s), new Vector2(0.92f * s, -0.2f * s), new Vector2(s, 0) }, 11, rock, x);
            // A rough hill and a few pines, so the top never reads as a flat coin.
            kit.Lathe(at, new[] { new Vector2(s, 0), new Vector2(0.72f * s, 0.16f * s), new Vector2(0.34f * s, 0.2f * s), new Vector2(0, 0.34f * s) }, 7, crown, x);
            for (var i = 0; i < 5; i++)
            {
                var turn = (i * 1.9f) + x;
                var foot = at + (new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * s * (0.45f + (0.07f * i))) + new Vector3(0, 0.1f * s, 0);
                var tall = s * (0.3f + (0.06f * (i % 3)));
                kit.Lathe(foot, new[] { new Vector2(0.11f * s, 0), new Vector2(0, tall) }, 6, rock.Lightened(0.04f));
            }
            // Hanging crags of several lengths.
            for (var i = 0; i < 6; i++, seed++)
            {
                var r = Mathf.PosMod(Mathf.Sin(seed * 57.31f) * 913.7f, 1f);
                var turn = i * Mathf.Tau / 6f;
                var off = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * s * (i == 0 ? 0f : 0.48f);
                var length = s * (i == 0 ? 1.7f : 0.45f + (r * 0.8f));
                kit.Lathe(at + off + new Vector3(0, (-0.4f * s) - length, 0), new[] { new Vector2(0, 0), new Vector2(0.16f * s, length * 0.55f), new Vector2(0.34f * s, length) }, 6, rock.Darkened(r * 0.18f), r * 6f);
            }

            var keep = at + new Vector3(0.2f * s, 0, -0.1f);
            kit.Lathe(keep, new[] { new Vector2(0.17f * s, 0), new Vector2(0.14f * s, 0.55f * s), new Vector2(0.2f * s, 0.6f * s) }, 8, rock.Lightened(0.1f));
            kit.Lathe(keep + new Vector3(0, 0.6f * s, 0), new[] { new Vector2(0.2f * s, 0), new Vector2(0, 0.4f * s) }, 8, crown.Darkened(0.2f));
            kit.Box(keep + new Vector3(0, 0.36f * s, 0.17f * s), new Vector3(0.07f, 0.12f, 0.04f) * s, new Color("ffc98a"));
            kit.Box(at + new Vector3(-0.45f * s, 0.2f * s, 0.15f), new Vector3(0.3f, 0.24f, 0.26f) * s, rock.Lightened(0.14f), x);
        }

        AddChild(new MeshInstance3D { Mesh = kit.Commit(haze), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    private ShaderMaterial Sheet(Shader shader, Vector3 at, Vector2 size, float density, float seed)
    {
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("density", density);
        material.SetShaderParameter("seed", seed);
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = size, Material = material },
            Position = at,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        return material;
    }

    /// <summary>Opens (or lets close) the cloud over one zone, tinted by who is inside.</summary>
    public void Part(ZoneId zone, bool open, Color tint = default)
    {
        _wanted[(int)zone] = open ? 1f : 0f;
        if (open)
        {
            _fog[(int)zone]!.SetShaderParameter(Tint, tint);
            _glow[(int)zone].LightColor = tint;
        }
    }

    public bool IsOpen(int zone) => _wanted[zone] > 0f;

    public override void _Process(double delta)
    {
        for (var i = 0; i < 9; i++)
        {
            if (_part[i] == _wanted[i])
            {
                continue;
            }

            // Opens in an eighth of a second so a reveal is never late; closes gently.
            var rate = _wanted[i] > _part[i] ? 8f : 1.4f;
            _part[i] = Mathf.MoveToward(_part[i], _wanted[i], (float)delta * rate);
            _fog[i]!.SetShaderParameter(Part_, _part[i]);
            _glow[i].LightEnergy = _part[i] * 1.6f;
            _glow[i].Visible = _part[i] > 0f;
        }
    }
}

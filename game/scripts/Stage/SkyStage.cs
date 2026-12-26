using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Game.Views;

namespace IGL.Game.Stage;

/// <summary>Where the camera stands and how much the table is darkened behind the interface.</summary>
public enum StageMood
{
    /// <summary>The playing view: everything framed between screen y 110 and 880.</summary>
    Match,

    /// <summary>Low, slowly circling view for the start screen; lightly darkened.</summary>
    Attract,

    /// <summary>Pushed in and well darkened, for screens that carry text.</summary>
    Backdrop,
}

/// <summary>
/// The Sky Table: the 3D world behind the 2D interface. Plane (1920x1080, y down) maps to
/// x = (px - 960)/100, z = (py - 540)/100. For other screens: <see cref="SetMood"/>,
/// <see cref="ScreenOf(ArenaPoint)"/>, <see cref="LowQuality"/>.
/// </summary>
public sealed partial class SkyStage : Node3D
{
    private const float Fov = 26f;
    private const float FocalPixels = 2338.8f; // 540 / tan(Fov / 2)
    private const float AsideFov = 39f;
    private const float AsideRight = 340f; // design pixels
    private const float AsideUp = 100f;     // the leaderboard line runs under the table

    private static SkyStage? _current;

    private readonly Camera3D _camera = new() { Fov = Fov, Current = true };
    private static readonly StringName Shade = "shade";
    private static readonly StringName Spot = "spot";
    private float _spot;
    private Vector2 _spotAt;

    private ShaderMaterial _grade = null!;
    private readonly ColorRect _dim = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly DirectionalLight3D _sun = new();
    private readonly Godot.Environment _env = new();
    private Vector3 _eye;
    private Vector3 _look;
    private Vector3 _homeEye;
    private Vector3 _homeLook;
    private float _shade;
    private float _push;
    private float _pushWanted;
    private Vector3 _pushAt;
    private float _clock;
    private float _focus;
    private Vector3 _focusA;
    private Vector3 _focusB;
    private float _aside; // 0 = framed for play, 1 = moved right of the start screen's title
    private bool _low;
    private StageMood? _forced;
    private StageMood _auto = StageMood.Match;

    /// <summary>Null when no match view has been created.</summary>
    public static SkyStage? Current => _current is not null && IsInstanceValid(_current) ? _current : null;

    public ArenaGraph Arena { get; } = new();

    internal Stronghold Table { get; private set; } = null!;

    internal CloudField Clouds { get; private set; } = null!;

    internal GroundFx Ground { get; private set; } = null!;

    /// <summary>No camera moves, slower clouds.</summary>
    public bool ReducedMotion { get; set; }

    /// <summary>Counts camera changes, so 2D labels redraw only when they moved.</summary>
    public int Version { get; private set; }

    /// <summary>Drops ambient occlusion, anti-aliasing and a quarter of the 3D resolution.</summary>
    public bool LowQuality
    {
        get => _low;
        set
        {
            _low = value;
            ApplyQuality();
        }
    }

    /// <summary>The stage, built under <paramref name="owner"/> by whichever view binds first.</summary>
    internal static SkyStage Ensure(Node owner)
    {
        if (Current is { } stage)
        {
            return stage;
        }

        _current = new SkyStage { Name = "SkyStage" };
        owner.AddChild(_current);
        return _current;
    }

    /// <summary>Overrides the mood chosen from the game phase; null hands it back.</summary>
    public void SetMood(StageMood? mood) => _forced = mood;

    internal void SetPhaseMood(StageMood mood) => _auto = mood;

    /// <summary>The start screen's framing: the table is small and off to the right.</summary>
    internal bool Aside => (_forced ?? _auto) == StageMood.Attract;

    /// <summary>A gentle lean towards a plane point; amount 0..1.</summary>
    internal void Push(Vector2 plane, float amount)
    {
        _pushAt = To3D(plane, 0f);
        _pushWanted = Mathf.Clamp(amount, 0f, 1f);
    }

    public static Vector3 To3D(Vector2 plane, float height) =>
        new((plane.X - 960f) / 100f, height, (plane.Y - 540f) / 100f);

    /// <summary>Design-space (1920x1080) position of a plane point standing on the table.</summary>
    public Vector2 ScreenOf(ArenaPoint point) => ScreenOf(ArenaLayout.ToGodot(point));

    public Vector2 ScreenOf(Vector2 plane) => Project(To3D(plane, Table.HeightAt(plane)));

    public Vector2 ScreenOf(Vector2 plane, float above) =>
        Project(To3D(plane, Table.HeightAt(plane) + above));

    // Own projection rather than Camera3D.UnprojectPosition: it stays in design pixels at any window size.
    internal Vector2 Project(Vector3 world)
    {
        var v = (_camera.Transform.AffineInverse() * world) - new Vector3(_camera.HOffset, _camera.VOffset, 0);
        var k = Focal(_camera.Fov) / Mathf.Max(0.1f, -v.Z);
        return new Vector2(960f + (v.X * k), 540f - (v.Y * k));
    }

    private static Vector2 Project(Vector3 world, Transform3D camera)
    {
        var v = camera.AffineInverse() * world;
        var k = FocalPixels / Mathf.Max(0.1f, -v.Z);
        return new Vector2(960f + (v.X * k), 540f - (v.Y * k));
    }

    public override void _Ready()
    {
        ProcessPriority = -10; // the camera settles before views place their labels
        Table = new Stronghold(Arena);
        AddChild(Table);
        Clouds = new CloudField(Table);
        AddChild(Clouds);
        Ground = new GroundFx(Table);
        AddChild(Ground);
        BuildLight();
        AddChild(_camera);
        var layer = new CanvasLayer { Layer = -1 };
        AddChild(layer);
        _dim.Size = new Vector2(1920, 1080);
        _dim.Material = _grade = new ShaderMaterial { Shader = GD.Load<Shader>("res://art/shaders/grade.gdshader") };
        layer.AddChild(_dim);
        Fit();
        (_eye, _look) = (_homeEye, _homeLook);
        Aim();
        ApplyQuality();
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg == "--lowq")
            {
                LowQuality = true;
            }
        }
    }

    public override void _ExitTree()
    {
        if (_current == this)
        {
            _current = null;
        }
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        var mood = _forced ?? _auto;
        _push = Mathf.Lerp(_push, mood == StageMood.Match ? _pushWanted : 0f, 1f - Mathf.Exp(-1.6f * step));
        var eye = _homeEye;
        var look = _homeLook;
        var shade = 0f;
        var arm = _homeEye - _homeLook;
        if (mood == StageMood.Attract)
        {
            _clock += ReducedMotion ? 0f : step;
            look = _homeLook + new Vector3(0, -0.4f, -0.5f);
            var turned = arm.Rotated(Vector3.Right, 0.22f).Rotated(Vector3.Up, Mathf.Sin(_clock * 0.09f) * 0.28f);
            eye = look + (turned * 0.96f);
            shade = 0.30f;
        }
        else if (mood == StageMood.Backdrop)
        {
            look = _homeLook + new Vector3(0, 0, 0.4f);
            eye = look + (arm.Rotated(Vector3.Right, 0.1f) * 0.84f);
            shade = 0.64f;
        }
        else if (!ReducedMotion)
        {
            // A slow breath of parallax, and the lean towards the fight.
            _clock += step;
            look = _homeLook.Lerp(_pushAt, _push * 0.26f);
            eye = look + (arm * (1f - (_push * 0.1f)))
                + new Vector3(Mathf.Sin(_clock * 0.21f) * 0.22f, Mathf.Sin(_clock * 0.13f) * 0.12f, 0f);
        }

        Highlight(step);

        var weight = ReducedMotion ? 1f : 1f - Mathf.Exp(-4.5f * step);
        Frame(mood == StageMood.Attract ? 1f : 0f, weight);
        var next = _eye.Lerp(eye, weight);
        var at = _look.Lerp(look, weight);
        if (next.DistanceSquaredTo(_eye) > 1e-7f || at.DistanceSquaredTo(_look) > 1e-7f)
        {
            (_eye, _look) = (next, at);
            Aim();
        }

        _shade = Mathf.MoveToward(_shade, shade, step * (ReducedMotion ? 4f : 1.6f));
        _grade.SetShaderParameter(Shade, _shade);
        if (Fight is { } fight)
        {
            _spotAt = ScreenOf(fight) / new Vector2(1920, 1080);
        }

        _spot = Mathf.MoveToward(_spot, Fight is null ? 0f : 0.3f, step * 1.2f);
        _grade.SetShaderParameter(Spot, new Vector3(_spotAt.X, _spotAt.Y, _spot));
    }

    /// <summary>The place a fight is deciding; lit like a revealed zone.</summary>
    internal Vector2? Fight { get; set; }

    // Up to two places in play stay bright; everything else drops back.
    private void Highlight(float step)
    {
        var first = -1;
        var second = -1;
        for (var i = 0; i < 9; i++)
        {
            if (!Clouds.IsOpen(i))
            {
                continue;
            }

            second = first;
            first = i;
        }

        var wanted = 0f;
        if (Fight is { } fight)
        {
            _focusA = _focusB = To3D(fight, 0f);
            wanted = 0.8f;
        }
        else if (first >= 0)
        {
            _focusA = To3D(ArenaLayout.ToGodot(Arena.Center((ZoneId)first)), 0f);
            _focusB = second < 0 ? _focusA : To3D(ArenaLayout.ToGodot(Arena.Center((ZoneId)second)), 0f);
            wanted = 0.8f;
        }

        var next = Mathf.MoveToward(_focus, wanted, step * (wanted > _focus ? 7f : 2f));
        if (next != _focus || next > 0f)
        {
            _focus = next;
            Table.Focus(_focusA, _focusB, _focus);
        }
    }

    // The start screen's title and action own the left: the lens widens and slides, so the whole table
    // stays visible on the right.
    private void Frame(float wanted, float weight)
    {
        var next = Mathf.Lerp(_aside, wanted, weight);
        if (Mathf.Abs(next - _aside) < 1e-4f)
        {
            return;
        }

        _aside = next;
        _camera.Fov = Mathf.Lerp(Fov, AsideFov, next);
        var perPixel = _eye.DistanceTo(_look) / Focal(_camera.Fov);
        _camera.HOffset = -AsideRight * next * perPixel;
        _camera.VOffset = -AsideUp * next * perPixel;
        Version++;
    }

    private static float Focal(float fov) => 540f / Mathf.Tan(Mathf.DegToRad(fov) / 2f);

    private void Aim()
    {
        _camera.Transform = new Transform3D(Basis.Identity, _eye).LookingAt(_look, Vector3.Up);
        Version++;
    }

    // Finds the camera that puts every part of the table inside the free band of the screen.
    private void Fit()
    {
        var points = new List<Vector3>();
        foreach (var shape in ArenaLayout.Zones)
        {
            foreach (var corner in shape.Outline)
            {
                points.Add(To3D(corner, 0f));
                points.Add(To3D(corner, 0.45f));
            }
        }

        points.Add(To3D(new Vector2(960, 1050), 0f));
        points.Add(To3D(new Vector2(960, 172), 2.0f)); // with room above it // the tower's roof
        var frame = new Rect2(60, 156, 1800, 718);

        var pitch = Mathf.DegToRad(50f);
        var back = new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch));
        var look = new Vector3(0, 0, 0.3f);
        var distance = 34f;
        for (var i = 0; i < 40; i++)
        {
            var camera = new Transform3D(Basis.Identity, look + (back * distance)).LookingAt(look, Vector3.Up);
            var box = new Rect2(Project(points[0], camera), Vector2.Zero);
            foreach (var p in points)
            {
                box = box.Expand(Project(p, camera));
            }

            var over = Math.Max(box.Size.X / frame.Size.X, box.Size.Y / frame.Size.Y);
            distance *= 1f + ((over - 1f) * 0.7f);
            var off = box.GetCenter() - frame.GetCenter();
            var perPixel = distance / FocalPixels;
            look += new Vector3(off.X * perPixel, 0, off.Y * perPixel / Mathf.Sin(pitch)) * 0.8f;
        }

        _homeLook = look;
        _homeEye = look + (back * distance);
    }

    private void BuildLight()
    {
        _env.BackgroundMode = Godot.Environment.BGMode.Color;
        _env.BackgroundColor = new Color("0a1022");
        _env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
        _env.AmbientLightColor = new Color("5a6bb8");
        _env.AmbientLightEnergy = 0.62f;
        _env.TonemapMode = Godot.Environment.ToneMapper.Filmic;
        _env.TonemapExposure = 1.05f;
        _env.SsaoRadius = 0.45f;
        _env.SsaoIntensity = 3.4f;
        _env.GlowEnabled = true;
        _env.GlowIntensity = 0.9f;
        _env.GlowHdrThreshold = 0.95f;
        _env.GlowBloom = 0.02f;
        AddChild(new WorldEnvironment { Environment = _env });

        // Low in the upper left: long warm shadows running right and towards the viewer.
        _sun.LightColor = new Color("ffc58a");
        _sun.LightEnergy = 2.9f;
        _sun.ShadowEnabled = true;
        _sun.ShadowBlur = 2.2f;
        _sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal;
        _sun.DirectionalShadowMaxDistance = 40f;
        _sun.RotationDegrees = new Vector3(-22f, -122f, 0f);
        AddChild(_sun);

        // Sky fill from the front right, about a third of the key, so shadowed faces keep their shape.
        var fill = new DirectionalLight3D { LightColor = new Color("5a6bb8"), LightEnergy = 0.95f };
        fill.RotationDegrees = new Vector3(-42f, 48f, 0f);
        AddChild(fill);
    }

    private void ApplyQuality()
    {
        if (!IsInsideTree())
        {
            return;
        }

        var view = GetViewport();
        view.Msaa3D = _low ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa4X;
        view.Scaling3DScale = _low ? 0.75f : 1f;
        _env.SsaoEnabled = !_low;
        _env.GlowEnabled = !_low;
    }
}

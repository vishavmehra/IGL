using System;
using System.Linq;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Game.Stage;
using IGL.Game.Views;

namespace IGL.Game.Fx;

/// <summary>The fight at the site: tracers across the deck, then light that says what Core decided.</summary>
public sealed partial class ImpactFx
{
    private const float FightSeconds = 1.9f;
    private const float WashAt = 0.6f;
    private const float TracerSeconds = 0.24f;
    private const int Tracers = 12;
    private const int Shards = 16;
    private const float SiteReach = 200f; // a bot this close to the site centre is in the fight
    private const float MarkAside = 250f; // plane units beside the site, clear of pieces and name

    private const int Puffs = 10;

    private const float RaiderGap = 122f; // plane units between raiders in one row

    // As many as the rules can ever count; the fight shows the number Core decided it with.
    private static readonly int MaxRaiders = new Balance().PathRevealsPerRound.Max() * new Balance().MaxSilhouettesPerReveal;
    private readonly Node3D[] _raiders = new Node3D[MaxRaiders];
    private int _attackers;
    private readonly MeshInstance3D[] _dust = new MeshInstance3D[Puffs];
    private readonly MeshInstance3D[] _tracers = new MeshInstance3D[Tracers];
    private readonly MeshInstance3D[] _shards = new MeshInstance3D[Shards];
    private readonly GroundFx.Ribbon[] _walls = new GroundFx.Ribbon[9];
    private static readonly StringName DustAlpha = "alpha";
    private GroundFx.Disc _wash = null!;
    private MeshInstance3D _flash = null!;
    private OmniLight3D _burst = null!;
    private ZoneId _site;
    private bool _held;
    private bool _celebrate;
    private float _fightAge = FightSeconds;

    private void BuildFight()
    {
        var bolt = new BoxMesh { Size = new Vector3(1f, 0.1f, 0.1f) };
        var stone = GD.Load<Shader>("res://art/shaders/stone.gdshader");
        for (var i = 0; i < MaxRaiders; i++)
        {
            _raiders[i] = Pieces.Enemy(stone);
            _stage.Ground.AddChild(_raiders[i]);
        }

        var quad = new QuadMesh { Size = Vector2.One };
        var puff = GD.Load<Shader>("res://art/shaders/puff.gdshader");
        for (var i = 0; i < Puffs; i++)
        {
            var material = new ShaderMaterial { Shader = puff, RenderPriority = 3 };
            material.SetShaderParameter("seed", i * 3.7f);
            _dust[i] = new MeshInstance3D { Mesh = quad, MaterialOverride = material, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            _stage.Ground.AddChild(_dust[i]);
        }
        for (var i = 0; i < Tracers; i++)
        {
            var colour = (i % 2 == 0 ? Palette.SignalRed : Palette.SkyBlue).Lightened(0.35f);
            _tracers[i] = _stage.Ground.NewSolid(bolt, colour);
        }

        var shard = Pieces.Shard(0.06f);
        for (var i = 0; i < Shards; i++)
        {
            _shards[i] = _stage.Ground.NewSolid(shard, Palette.Gold);
        }

        for (var i = 0; i < 9; i++)
        {
            _walls[i] = Loop(ArenaLayout.Zones[i].Outline, 0.16f);
        }

        _wash = _stage.Ground.NewDisc();
        _flash = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(1.9f, 1.0f) },
            MaterialOverride = Glow(),
            Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _stage.Ground.AddChild(_flash);
        _burst = new OmniLight3D { OmniRange = 3.2f, LightEnergy = 0f, Visible = false };
        _stage.Ground.AddChild(_burst);
    }

    // A soft warm ball of light, added over whatever stands there.
    private static StandardMaterial3D Glow() => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        BillboardKeepScale = true,
        NoDepthTest = true,
        DisableFog = true,
        RenderPriority = 4,
        AlbedoTexture = new GradientTexture2D
        {
            Width = 128,
            Height = 128,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(0.5f, 0f),
            Gradient = new Gradient
            {
                Offsets = new[] { 0f, 0.3f, 1f },
                Colors = new[] { new Color(1f, 0.9f, 0.68f, 0.85f), new Color(1f, 0.62f, 0.26f, 0.5f), new Color(1f, 0.45f, 0.15f, 0f) },
            },
        },
    };

    private void StartFight(ZoneId site, bool defendersWon, int attackers)
    {
        _attackers = Math.Min(attackers, MaxRaiders);
        _walls[(int)_site].Visible = false;
        _site = site;
        _held = defendersWon;
        _celebrate = false;
        _fightAge = 0f;
        Wake();
    }

    private void Celebrate(bool won) => _celebrate = won && _fightAge < FightSeconds;

    private Vector2 Site => ArenaLayout.ToGodot(_arena!.Center(_site));

    private void ShowFight()
    {
        if (_arena is null)
        {
            return;
        }

        var on = _fightAge < FightSeconds;
        var age = _fightAge - WashAt;
        var life = FightSeconds - WashAt;
        // A slow rise and fall on one site only: never a flash.
        var alpha = on && age > 0f ? Mathf.Clamp(Mathf.Min(age / 0.25f, (life - age) / 0.4f), 0f, 1f) : 0f;
        ShowTracers(on);
        _stage.Fight = on ? Site : null;

        var colour = _held ? Palette.Mint : Palette.SignalRed;
        var wall = _walls[(int)_site];
        // Held: a solid wall of light. Lost: the same wall broken.
        wall.Style(colour, dash: _held ? 0f : 0.55f);
        wall.Show(0f, wall.Length, alpha);
        _wash.Style(colour, 0.02f, 0f, 0.4f);
        var centre = Ground(Site, 0.07f);
        _wash.Show(centre, ReducedMotion ? 2f : 0.9f + (0.7f * EaseOut(age / 0.7f)), alpha * 0.7f);
        ShowRaiders(on);
        ShowDust(on);

        // Two soft swells of light as the sides clash, then the verdict's colour.
        var clash = on ? Swell(_fightAge - 0.18f) + Swell(_fightAge - 0.56f) : 0f;
        var strength = ReducedMotion ? alpha * 1.4f : (clash * 6f) + (alpha * 1.6f);
        _burst.Visible = strength > 0.01f;
        _burst.Position = centre + new Vector3(0, 0.9f, 0);
        _burst.LightColor = new Color(1f, 0.72f, 0.4f).Lerp(colour, alpha);
        _burst.LightEnergy = strength;
        // Warm light bursting where the two lines meet; two slow swells, well under 3 Hz.
        var burst = ReducedMotion ? 0f : Mathf.Min(1f, clash);
        _flash.Visible = burst > 0.01f;
        _flash.Position = Ground(Site + new Vector2(0, -80), 0.45f);
        _flash.Scale = Vector3.One * (0.6f + (burst * 0.7f));
        _flash.Transparency = 1f - burst;

        var outline = ArenaLayout.Zones[(int)_site].Outline;
        for (var i = 0; i < Shards; i++)
        {
            var shard = _shards[i];
            shard.Visible = _celebrate && alpha > 0f;
            if (!shard.Visible)
            {
                continue;
            }

            var plane = outline[0].Lerp(outline[1], (i + 0.5f) / Shards).Lerp(outline[3], i % 3 * 0.33f);
            var lift = ReducedMotion ? 0.8f : 0.3f + (1.3f * EaseOut(age / 1.1f) * (0.5f + ((i * 7) % 16 / 24f)));
            shard.Position = Ground(plane, lift);
            shard.Rotation = new Vector3(0, ReducedMotion ? 0f : age * 3f + i, 0);
            shard.Transparency = 1f - alpha;
        }
    }

    private static float Swell(float age) => age is < 0f or > 0.34f ? 0f : Mathf.Sin(age / 0.34f * Mathf.Pi);

    private Vector2 Approach(int index)
    {
        var approaches = _arena!.ApproachZones(_site is ZoneId.A_SITE or ZoneId.B_SITE ? _site : ZoneId.A_SITE);
        return ArenaLayout.ToGodot(_arena.Center(approaches[index % approaches.Count]));
    }

    // Up to three stand in one row above the squad; more make a second row behind, set off
    // sideways so no head hides another.
    private static Vector2 RaiderSlot(int index, int count)
    {
        var front = count <= 3 ? count : (count + 1) / 2;
        var back = count - front;
        var rear = index >= front;
        var inRow = rear ? index - front : index;
        var x = (inRow - (((rear ? back : front) - 1) / 2f)) * RaiderGap;
        if (front == back)
        {
            x += rear ? RaiderGap / 4f : -RaiderGap / 4f;
        }

        return new Vector2(x, rear ? -290f : -188f);
    }

    // Raiders pour in from the approaches; held, they are thrown back; lost, they take the middle.
    private void ShowRaiders(bool on)
    {
        var centre = Site;
        for (var i = 0; i < MaxRaiders; i++)
        {
            var raider = _raiders[i];
            raider.Visible = on && i < _attackers;
            if (!raider.Visible)
            {
                continue;
            }

            var slot = RaiderSlot(i, _attackers);
            var from = centre.Lerp(Approach(i), 0.8f) + new Vector2(slot.X * 0.3f, 0);
            var line = centre + slot;
            var rush = ReducedMotion ? 1f : EaseOut((_fightAge - (i * 0.03f)) / 0.5f);
            var after = ReducedMotion ? (_fightAge > WashAt ? 1f : 0f) : EaseOut((_fightAge - WashAt - 0.1f) / 0.55f);
            var end = _held ? line.Lerp(from, 0.3f) : centre + new Vector2(slot.X * 0.84f, slot.Y + 42f);
            var plane = from.Lerp(line, rush).Lerp(end, after);
            var hop = ReducedMotion || rush >= 1f ? 0f : Mathf.Abs(Mathf.Sin(_fightAge * 17f + i)) * 0.14f;
            raider.Position = Ground(plane, hop);
            var away = plane.DirectionTo(centre);
            var toppled = _held && !ReducedMotion ? after : 0f;
            raider.Rotation = new Vector3(-1.25f * toppled, Mathf.Atan2(away.X, away.Y), 0f);
            raider.Scale = Vector3.One * 1.45f * (_held ? 1f - (after * 0.55f) : 1f);
        }
    }

    // Dust kicked up where the two lines meet.
    private void ShowDust(bool on)
    {
        var centre = Site;
        for (var i = 0; i < Puffs; i++)
        {
            var age = _fightAge - 0.28f - (i * 0.035f);
            var puff = _dust[i];
            puff.Visible = on && !ReducedMotion && age is > 0f and < 0.8f;
            if (!puff.Visible)
            {
                continue;
            }

            var spread = new Vector2(((i * 67) % 320) - 160, ((i * 41) % 70) - 110);
            puff.Position = Ground(centre + spread, 0.25f + (age * 0.5f));
            puff.Scale = Vector3.One * (0.5f + (EaseOut(age / 0.8f) * 0.9f));
            puff.Transparency = 0f;
            ((ShaderMaterial)puff.MaterialOverride).SetShaderParameter(DustAlpha, (1f - (age / 0.8f)) * 0.75f);
        }
    }

    private void ShowTracers(bool on)
    {
        var approaches = _arena!.ApproachZones(_site is ZoneId.A_SITE or ZoneId.B_SITE ? _site : ZoneId.A_SITE);
        var centre = Site;
        for (var i = 0; i < Tracers; i++)
        {
            var tracer = _tracers[i];
            var age = _fightAge - (i * 0.05f);
            var life = ReducedMotion ? 0.5f : TracerSeconds;
            if (!on || age < 0f || age >= life)
            {
                tracer.Visible = false;
                continue;
            }

            // Attackers and defenders take turns; the spread is fixed, so no randomness is needed.
            var approach = ArenaLayout.ToGodot(_arena.Center(approaches[(i / 2) % approaches.Count]));
            var spread = new Vector2(((i * 37) % 90) - 45, ((i * 53) % 50) - 25);
            var from = centre.Lerp(approach, 0.75f) + (spread * 0.5f);
            var to = centre + spread;
            if (i % 2 != 0)
            {
                if (!Defender(centre, i / 2, out var shooter))
                {
                    tracer.Visible = false;
                    continue;
                }

                to = from;
                from = shooter;
            }

            var a = Ground(from, 0.55f);
            var b = Ground(to, 0.45f);
            var t = age / life;
            var head = ReducedMotion ? b : a.Lerp(b, Mathf.Min(1f, t * 1.4f));
            var tail = ReducedMotion ? a : a.Lerp(b, Mathf.Clamp((t * 1.6f) - 0.6f, 0f, 0.96f));
            var along = head - tail;
            if (along.LengthSquared() < 0.001f)
            {
                tracer.Visible = false;
                continue;
            }

            var x = along.Normalized();
            var z = x.Cross(Vector3.Up).Normalized();
            tracer.Transform = new Transform3D(new Basis(x * along.Length(), z.Cross(x), z), (head + tail) / 2f);
            tracer.Transparency = ReducedMotion ? 1f - (Fade(age, life) * 0.7f) : 0f;
            tracer.Visible = true;
        }
    }

    private bool Defender(Vector2 centre, int turn, out Vector2 at)
    {
        for (var k = 0; k < _botCount; k++)
        {
            var bot = (turn + k) % _botCount;
            if (_bots[bot].DistanceTo(centre) <= SiteReach)
            {
                at = _bots[bot];
                return true;
            }
        }

        at = default;
        return false;
    }

    // A check or a cross in a disc, so the verdict never rests on colour.
    private void DrawOutcomeMark()
    {
        var age = _fightAge - WashAt;
        if (_fightAge >= FightSeconds || age <= 0f)
        {
            return;
        }

        var alpha = Mathf.Clamp(Mathf.Min(age / 0.25f, (FightSeconds - WashAt - age) / 0.4f), 0f, 1f);
        var edge = new Color(_held ? Palette.Mint : Palette.SignalRed, alpha);
        var mark = _stage.ScreenOf(Site + new Vector2(Site.X < 960f ? -MarkAside : MarkAside, -40f), 0.6f);
        DrawCircle(mark, 46f, new Color(Palette.Navy, alpha * 0.94f));
        DrawArc(mark, 46f, 0f, Mathf.Tau, 48, edge, 5f, true);
        if (_held)
        {
            DrawLine(mark + new Vector2(-22, 1), mark + new Vector2(-7, 17), edge, 11f, true);
            DrawLine(mark + new Vector2(-7, 17), mark + new Vector2(23, -15), edge, 11f, true);
        }
        else
        {
            DrawLine(mark + new Vector2(-18, -18), mark + new Vector2(18, 18), edge, 11f, true);
            DrawLine(mark + new Vector2(-18, 18), mark + new Vector2(18, -18), edge, 11f, true);
        }
    }
}

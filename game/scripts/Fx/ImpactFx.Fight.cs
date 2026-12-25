using Godot;
using IGL.Core.Arena;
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
    private const float MarkDrop = 150f;  // plane units towards the viewer, below the pieces

    private readonly MeshInstance3D[] _tracers = new MeshInstance3D[Tracers];
    private readonly MeshInstance3D[] _shards = new MeshInstance3D[Shards];
    private readonly GroundFx.Ribbon[] _walls = new GroundFx.Ribbon[9];
    private GroundFx.Disc _wash = null!;
    private OmniLight3D _burst = null!;
    private ZoneId _site;
    private bool _held;
    private bool _celebrate;
    private float _fightAge = FightSeconds;

    private void BuildFight()
    {
        var bolt = new BoxMesh { Size = new Vector3(1f, 0.035f, 0.035f) };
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
        _burst = new OmniLight3D { OmniRange = 3.2f, LightEnergy = 0f, Visible = false };
        _stage.Ground.AddChild(_burst);
    }

    private void StartFight(ZoneId site, bool defendersWon)
    {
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
        _burst.Visible = alpha > 0f;
        _burst.Position = centre + new Vector3(0, 0.9f, 0);
        _burst.LightColor = colour;
        _burst.LightEnergy = alpha * 1.4f;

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
        var mark = _stage.ScreenOf(Site + new Vector2(0, MarkDrop), 0.3f);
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

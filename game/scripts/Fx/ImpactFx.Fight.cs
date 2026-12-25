using Godot;
using IGL.Core.Arena;
using IGL.Game.Views;

namespace IGL.Game.Fx;

/// <summary>The fight at the site: a few tracers, then a wash that says what Core decided.</summary>
public sealed partial class ImpactFx
{
    private const float FightSeconds = 1.9f;
    private const float WashAt = 0.6f;
    private const float TracerSeconds = 0.24f;
    private const int Tracers = 12;
    private const float SiteReach = 200f; // a bot this close to the site centre is in the fight
    private const float MarkDrop = 100f;  // below the bots and their call-signs

    private ZoneId _site;
    private bool _held;
    private bool _celebrate;
    private float _fightAge = FightSeconds;

    private void StartFight(ZoneId site, bool defendersWon)
    {
        _site = site;
        _held = defendersWon;
        _celebrate = false;
        _fightAge = 0f;
        Wake();
    }

    private void Celebrate(bool won) => _celebrate = won && _fightAge < FightSeconds;

    private void DrawFight()
    {
        if (_fightAge >= FightSeconds || _arena is null)
        {
            return;
        }

        var centre = ArenaLayout.ToGodot(_arena.Center(_site));
        var wash = _fightAge - WashAt;
        if (wash > 0f)
        {
            DrawOutcome(centre, wash);
        }

        DrawTracers(centre);
    }

    private void DrawTracers(Vector2 centre)
    {
        var approaches = _arena!.ApproachZones(_site);
        for (var i = 0; i < Tracers; i++)
        {
            var age = _fightAge - (i * 0.05f);
            var life = ReducedMotion ? 0.5f : TracerSeconds;
            if (age < 0f || age >= life)
            {
                continue;
            }

            // Attackers and defenders take turns; the spread is fixed, so no randomness is needed.
            var attacking = i % 2 == 0;
            var approach = ArenaLayout.ToGodot(_arena.Center(approaches[(i / 2) % approaches.Count]));
            var spread = new Vector2(((i * 37) % 90) - 45, ((i * 53) % 50) - 25);
            var from = centre.Lerp(approach, 0.75f) + (spread * 0.5f);
            var to = centre + spread;
            if (!attacking)
            {
                if (!Defender(centre, i / 2, out var shooter))
                {
                    continue;
                }

                to = from;
                from = shooter;
            }

            var colour = attacking ? Palette.SignalRed : Palette.SkyBlue;
            if (ReducedMotion)
            {
                DrawLine(from, to, new Color(colour, Fade(age, life) * 0.6f), 3f, true);
                continue;
            }

            var t = age / life;
            var head = from.Lerp(to, Mathf.Min(1f, t * 1.4f));
            var tail = from.Lerp(to, Mathf.Max(0f, (t * 1.6f) - 0.6f));
            DrawLine(tail, head, new Color(colour, 0.95f), 5f, true);
            DrawCircle(head, 5f, new Color(Palette.CloudWhite, 0.95f));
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

    private void DrawOutcome(Vector2 centre, float age)
    {
        var life = FightSeconds - WashAt;
        // A slow rise and fall on one site only: never a flash.
        var alpha = Mathf.Clamp(Mathf.Min(age / 0.25f, (life - age) / 0.4f), 0f, 1f);
        var colour = _held ? Palette.Mint : Palette.SignalRed;
        var zone = (int)_site;
        var outline = ArenaLayout.Zones[zone].Outline;
        DrawColoredPolygon(outline, new Color(colour, alpha * 0.2f));

        // Held: a solid wall and a check. Lost: a broken wall and a cross.
        var edge = new Color(colour, alpha);
        var mark = centre + new Vector2(0, MarkDrop);
        DrawCircle(mark, 40f, new Color(Palette.Navy, alpha * 0.92f));
        DrawArc(mark, 40f, 0f, Mathf.Tau, 48, edge, 4f, true);
        if (_held)
        {
            DrawZoneRim(zone, 1f, edge, 8f);
            DrawLine(mark + new Vector2(-19, 1), mark + new Vector2(-6, 14), edge, 9f, true);
            DrawLine(mark + new Vector2(-6, 14), mark + new Vector2(20, -13), edge, 9f, true);
        }
        else
        {
            for (var i = 1; i < _rims[zone].Length; i++)
            {
                DrawDashedLine(_rims[zone][i - 1], _rims[zone][i], edge, 8f, 26f);
            }

            DrawLine(mark + new Vector2(-15, -15), mark + new Vector2(15, 15), edge, 9f, true);
            DrawLine(mark + new Vector2(-15, 15), mark + new Vector2(15, -15), edge, 9f, true);
        }

        if (_celebrate)
        {
            DrawCelebration(centre, age, alpha);
        }
    }

    /// <summary>Restrained: two gold echoes of the site and a few diamonds lifting off its top edge.</summary>
    private void DrawCelebration(Vector2 centre, float age, float alpha)
    {
        var zone = (int)_site;
        for (var i = 0; i < 2; i++)
        {
            var t = ReducedMotion ? 0.5f : Mathf.Clamp((age - (i * 0.35f)) / 0.8f, 0f, 1f);
            if (t > 0f)
            {
                var fade = ReducedMotion ? alpha : alpha * (1f - t);
                DrawZoneRim(zone, 1.03f + (EaseOut(t) * (0.12f + (i * 0.03f))), new Color(Palette.Gold, fade), 4f);
            }
        }

        var outline = ArenaLayout.Zones[zone].Outline;
        var left = outline[0].X;
        var width = outline[1].X - left;
        var lift = ReducedMotion ? 40f : 90f * EaseOut(age / 1.1f);
        for (var i = 0; i < 9; i++)
        {
            var at = new Vector2(left + (width * (i + 0.5f) / 9f), outline[0].Y - 14f - (lift * (0.5f + ((i * 4) % 9 / 16f))));
            var size = i % 2 == 0 ? 9f : 6f;
            var gold = new Color(Palette.Gold, alpha);
            DrawSetTransform(at, Mathf.Pi / 4f, Vector2.One);
            DrawRect(new Rect2(-size / 2f, -size / 2f, size, size), gold);
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }
}

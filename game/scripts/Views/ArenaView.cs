using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>The static tactical board. Drawn once; Godot keeps the commands until the next redraw.</summary>
public partial class ArenaView : Node2D, IGameView
{
    private const int Zones = 9;

    private readonly string[] _names = new string[Zones];
    private readonly Vector2[][] _rims = new Vector2[Zones][];
    private ArenaGraph? _arena;
    private readonly string[] _keys = new string[Zones];
    private bool _keyboard;

    public void Bind(IGameHost host)
    {
        _arena = host.Arena;
        ZIndex = -2;
        for (var i = 0; i < Zones; i++)
        {
            _names[i] = Strings.Get("ZONE_" + (ZoneId)i);
            // PlayerInput maps keys 1-9 to zones in ZoneId order.
            _keys[i] = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var outline = ArenaLayout.Zones[i].Outline;
            _rims[i] = new Vector2[outline.Length + 1];
            outline.CopyTo(_rims[i], 0);
            _rims[i][outline.Length] = outline[0];
        }

        QueueRedraw();
    }

    public void OnEvent(GameEvent e)
    {
    }

    public void Refresh(SessionView view)
    {
        if (view.KeyboardMode != _keyboard)
        {
            _keyboard = view.KeyboardMode;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_arena is null)
        {
            return;
        }

        DrawBoard();
        DrawRoutes(_arena);
        for (var i = 0; i < Zones; i++)
        {
            DrawZone(i);
        }
    }

    private void DrawBoard()
    {
        DrawRect(new Rect2(0, 0, 1920, 1080), Palette.Navy);
        var grid = new Color(Palette.ZoneOutline, 0.28f);
        for (var x = 60; x < 1920; x += 60)
        {
            DrawLine(new Vector2(x, 0), new Vector2(x, 1080), grid, 1f);
        }

        for (var y = 60; y < 1080; y += 60)
        {
            DrawLine(new Vector2(0, y), new Vector2(1920, y), grid, 1f);
        }

        // The attackers' edge, broken where the hit countdown sits.
        var edge = new Color(Palette.SignalRed, 0.55f);
        DrawDashedLine(new Vector2(40, 108), new Vector2(850, 108), edge, 4f, 18f);
        DrawDashedLine(new Vector2(1070, 108), new Vector2(1640, 108), edge, 4f, 18f);
    }

    private void DrawRoutes(ArenaGraph arena)
    {
        var spawn = ArenaLayout.ToGodot(arena.DefenderSpawn);
        var route = new Color(Palette.SkyBlue, 0.22f);
        DrawDashedLine(spawn, ArenaLayout.ToGodot(arena.Center(ZoneId.A_SITE)), route, 5f, 14f);
        DrawDashedLine(spawn, ArenaLayout.ToGodot(arena.Center(ZoneId.MID)), route, 5f, 14f);
        DrawDashedLine(spawn, ArenaLayout.ToGodot(arena.Center(ZoneId.B_SITE)), route, 5f, 14f);

        // Corridors: a band between centres, mostly hidden under the zones drawn afterwards.
        for (var i = 0; i < Zones; i++)
        {
            foreach (var other in arena.Neighbours((ZoneId)i))
            {
                if ((int)other < i)
                {
                    continue;
                }

                var a = ArenaLayout.ToGodot(arena.Center((ZoneId)i));
                var b = ArenaLayout.ToGodot(arena.Center(other));
                DrawLine(a, b, new Color(Palette.CloudWhite, 0.35f), 50f);
                DrawLine(a, b, Palette.ZoneOutline, 44f);
            }
        }

        DrawFallbackSpot(spawn);
    }

    // Shaped and named like a place on the map: a plain empty rectangle read as a text field.
    private void DrawFallbackSpot(Vector2 spawn)
    {
        Vector2[] rim =
        {
            spawn + new Vector2(-140, -44), spawn + new Vector2(140, -44), spawn + new Vector2(185, 16),
            spawn + new Vector2(140, 76), spawn + new Vector2(-140, 76), spawn + new Vector2(-185, 16),
        };
        DrawColoredPolygon(rim, Palette.ZoneOutline.Darkened(0.3f));
        var edge = new Color(Palette.SkyBlue, 0.85f);
        for (var i = 0; i < rim.Length; i++)
        {
            DrawDashedLine(rim[i], rim[(i + 1) % rim.Length], edge, 4f, 16f);
        }

        // Under the bots and their call-signs, which rest around the centre.
        MapDraw.Centred(this, spawn + new Vector2(0, 54), Strings.Get(Strings.UiMapFallback), 26, Palette.CloudWhite);
    }

    private void DrawZone(int index)
    {
        var zone = ArenaLayout.Zones[index];
        var fill = Palette.ZoneOutline.Darkened(zone.Site ? 0.18f : 0.42f);
        DrawColoredPolygon(zone.Outline, fill);
        DrawPolyline(_rims[index], new Color(Palette.CloudWhite, zone.Site ? 0.95f : 0.65f), zone.Site ? 5f : 3f, true);

        if ((ZoneId)index == ZoneId.TOWER)
        {
            // Raised: a second inner wall.
            DrawRect(new Rect2(872, 152, 176, 186), new Color(Palette.CloudWhite, 0.25f), false, 2f);
        }

        if (zone.Site)
        {
            var box = new Rect2(zone.Outline[0] + new Vector2(14, 14), zone.Outline[2] - zone.Outline[0] - new Vector2(28, 28));
            DrawRect(box, new Color(Palette.Gold, 0.5f), false, 2f);
        }

        DrawName(index, zone);
    }

    /// <summary>The zone name, with its key cap on the left in keyboard mode; the pair stays centred.</summary>
    private void DrawName(int index, in ArenaLayout.Shape zone)
    {
        if (!_keyboard)
        {
            MapDraw.Centred(this, zone.Label, _names[index], zone.FontSize, Palette.CloudWhite);
            return;
        }

        const float cap = 32f;
        const float gap = 8f;
        var left = zone.Label.X - ((cap + gap + MapDraw.Width(_names[index], zone.FontSize)) / 2f);
        var box = new Rect2(left, zone.Label.Y - (cap / 2f), cap, cap);
        DrawRect(box, Palette.Navy);
        DrawRect(box, Palette.Gold, false, 3f);
        MapDraw.Centred(this, box.GetCenter(), _keys[index], 28, Palette.Gold);
        MapDraw.Text(this, new Vector2(left + cap + gap, zone.Label.Y + (zone.FontSize * 0.36f)),
            _names[index], zone.FontSize, Palette.CloudWhite);
    }
}

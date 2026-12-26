using System.Globalization;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>Raises the Sky Table and floats the zone names over it.</summary>
public partial class ArenaView : Node2D, IGameView
{
    private const int Zones = 9;
    private const float PushSeconds = 8f; // the camera starts leaning in this long before the hit

    private readonly string[] _names = new string[Zones];
    private readonly string[] _keys = new string[Zones];
    private string _fallback = "";
    private SkyStage _stage = null!;
    private int _drawn = -1;
    private bool _keyboard;
    private bool _labels;
    private Vector2 _pushTarget = new(960, 560);

    public void Bind(IGameHost host)
    {
        ZIndex = -2;
        _stage = SkyStage.Ensure(this);
        _fallback = Strings.Get(Strings.UiMapFallback);
        for (var i = 0; i < Zones; i++)
        {
            _names[i] = Strings.Get("ZONE_" + (ZoneId)i);
            // PlayerInput maps keys 1-9 to zones in ZoneId order.
            _keys[i] = (i + 1).ToString(CultureInfo.InvariantCulture);
        }
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case FightResolved fight:
                _pushTarget = ArenaLayout.ToGodot(_stage.Arena.Center(fight.Site));
                break;
            case PhaseChanged { To: Phase.RoundIntro }:
            case ResetCompleted:
                _pushTarget = new Vector2(960, 560);
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        var match = MapDraw.OnTable(view.Phase);
        _stage.SetPhaseMood(match ? StageMood.Match
            : view.Phase == Phase.Attract ? StageMood.Attract : StageMood.Backdrop);
        var push = view.Phase == Phase.RoundResolve ? 1f
            : view.HitIn is { } left ? 1f - ((float)left / PushSeconds) : 0f;
        _stage.Push(_pushTarget, push);
        if (view.KeyboardMode != _keyboard || match != _labels)
        {
            (_keyboard, _labels) = (view.KeyboardMode, match);
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (_drawn != _stage.Version)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        _drawn = _stage.Version;
        if (!_labels)
        {
            return;
        }

        for (var i = 0; i < Zones; i++)
        {
            DrawName(i);
        }

        // On the start screen the table is small and this name would run into B SITE.
        if (_stage.Aside)
        {
            return;
        }

        // Beside its deck: the middle of the lower edge belongs to the HUD.
        var home = _stage.ScreenOf(new Vector2(1165, 1004), 0.1f);
        var half = MapDraw.TitleWidth(_fallback, 34) / 2f;
        MapDraw.Title(this, home + new Vector2(half + 14f, 0), _fallback, 34, MapDraw.Dim.Lightened(0.35f));
    }

    /// <summary>The zone name, with its key cap on the left in keyboard mode; the pair stays centred.</summary>
    private void DrawName(int index)
    {
        var zone = ArenaLayout.Zones[index];
        var at = _stage.ScreenOf(zone.Label, zone.Lift);
        // The fight camera pans; no name may slide under the score or the clock (HudView.Draw).
        if (at.X > 1480f)
        {
            at.Y = Mathf.Max(at.Y, 218f);
        }
        else if (at.X is > 780f and < 1140f)
        {
            at.Y = Mathf.Max(at.Y, 186f);
        }

        var colour = zone.Site ? Palette.CloudWhite : new Color(0.93f, 0.91f, 0.87f);
        if (!_keyboard)
        {
            MapDraw.Title(this, at, _names[index], zone.FontSize, colour);
            return;
        }

        const float cap = 34f;
        const float gap = 9f;
        var left = at.X - ((cap + gap + MapDraw.TitleWidth(_names[index], zone.FontSize)) / 2f);
        var box = new Rect2(left, at.Y - (cap / 2f), cap, cap);
        DrawRect(box.Grow(2f), Palette.Gold);
        DrawRect(box, Palette.Navy);
        MapDraw.Centred(this, box.GetCenter(), _keys[index], 28, Palette.Gold);
        var half = MapDraw.TitleWidth(_names[index], zone.FontSize) / 2f;
        MapDraw.Title(this, new Vector2(left + cap + gap + half, at.Y), _names[index], zone.FontSize, colour);
    }
}

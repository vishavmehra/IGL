using System.Globalization;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Views;

namespace IGL.Game.Fx;

/// <summary>
/// Short visual reactions to calls, orders and fights. Above the map, below bots, silhouettes and
/// the HUD (ZIndex -1; add it before SquadView), so nothing the player must read is ever covered.
/// Nothing blinks: every element appears once and fades.
/// </summary>
public sealed partial class ImpactFx : Control, IGameView
{
    // Display timing only, not game numbers. All of it ends inside the 2 s round summary.
    private const float CallSeconds = 1.1f;
    private const float MinorSeconds = 0.9f;
    private const float FriendlySeconds = 1.3f;
    private const float RingRadius = 66f;
    private const int Capacity = 6;
    private const int PointsSize = 48;

    private struct CallMark
    {
        public CallVerdict Verdict;
        public Vector2 At;
        public string Points;
        public float Age;
        public float Life;
    }

    private readonly CallMark[] _calls = new CallMark[Capacity];
    private int _used;
    private ArenaGraph? _arena;

    /// <summary>Set from Settings: no shake, flashes or fast movement.</summary>
    public bool ReducedMotion { get; set; }

    private bool Idle => _used == 0 && _orderAge >= OrderSeconds && _fightAge >= FightSeconds;

    public void Bind(IGameHost host)
    {
        _arena = host.Arena;
        ZIndex = -1;
        MouseFilter = MouseFilterEnum.Ignore;
        BuildRims();
        SetProcess(false);
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            case CallScored scored:
                AddCall(scored.Record);
                break;
            case SquadPlanChanged changed:
                StartSweep(changed.Plans);
                break;
            case OrderAccepted:
                Acknowledge();
                break;
            case FightResolved fight:
                StartFight(fight.Site, fight.DefendersWon);
                break;
            case RoundEnded ended:
                Celebrate(ended.Won);
                break;
            case PhaseChanged changed when changed.To == Phase.RoundIntro || !MapDraw.InMatch(changed.To):
                Clear();
                break;
            case ResetCompleted:
                Clear();
                System.Array.Clear(_bots);
                _botCount = 0;
                break;
        }
    }

    public void Refresh(SessionView view)
    {
        Visible = MapDraw.InMatch(view.Phase);
        RememberBots(view);
    }

    public override void _Process(double delta)
    {
        var step = (float)delta;
        for (var i = _used - 1; i >= 0; i--)
        {
            _calls[i].Age += step;
            if (_calls[i].Age >= _calls[i].Life)
            {
                _calls[i] = _calls[--_used];
            }
        }

        _orderAge += step;
        _fightAge += step;
        QueueRedraw(); // the last one, when idle, wipes the canvas
        if (Idle)
        {
            SetProcess(false);
        }
    }

    public override void _Draw()
    {
        DrawFight();
        DrawOrder();
        for (var i = 0; i < _used; i++)
        {
            DrawCall(in _calls[i]);
        }
    }

    private void Wake()
    {
        SetProcess(true);
        QueueRedraw();
    }

    private void Clear()
    {
        _used = 0;
        _orderAge = OrderSeconds;
        _fightAge = FightSeconds;
        SetProcess(false);
        QueueRedraw();
    }

    private void AddCall(CallRecord record)
    {
        if (record.Said is not { } zone)
        {
            return;
        }

        if (_used == Capacity)
        {
            _calls[0] = _calls[--_used];
        }

        var points = record.Points == 0 ? ""
            : (record.Points > 0 ? "+" : "−") + Mathf.Abs(record.Points).ToString(CultureInfo.InvariantCulture);
        _calls[_used++] = new CallMark
        {
            Verdict = record.Verdict,
            // Where a lone silhouette stands, so the ring frames what the player saw.
            At = ArenaLayout.ToGodot(RevealPoints.For(zone)[0]),
            Points = points,
            Life = record.Verdict switch
            {
                CallVerdict.Correct or CallVerdict.Adjacent => CallSeconds,
                CallVerdict.FriendlyFire => FriendlySeconds,
                _ => MinorSeconds,
            },
        };
        Wake();
    }

    private static float Fade(float age, float life) => Mathf.Clamp(Mathf.Min(age / 0.08f, (life - age) / 0.3f), 0f, 1f);

    private static float EaseOut(float t)
    {
        var left = 1f - Mathf.Clamp(t, 0f, 1f);
        return 1f - (left * left * left);
    }

    private void DrawCall(in CallMark call)
    {
        var alpha = Fade(call.Age, call.Life);
        // How far the mark has settled: 1 at once when motion is reduced.
        var settle = ReducedMotion ? 1f : EaseOut(call.Age / 0.22f);
        switch (call.Verdict)
        {
            case CallVerdict.Correct:
                DrawLock(call.At, new Color(Palette.Mint, alpha), settle);
                break;
            case CallVerdict.Adjacent:
                // Broken ring: "close", readable without colour.
                var radius = Mathf.Lerp(RingRadius * 1.3f, RingRadius, settle);
                for (var i = 0; i < 12; i++)
                {
                    var from = i * Mathf.Tau / 12f;
                    DrawArc(call.At, radius, from, from + 0.3f, 6, new Color(Palette.Gold, alpha), 4f, true);
                }

                break;
            case CallVerdict.FriendlyFire:
                // A "not that one" sign in the friendly colour: circle like a teammate, struck through.
                var blue = new Color(Palette.SkyBlue, alpha);
                var slash = new Vector2(1f, 1f).Normalized() * 46f;
                DrawArc(call.At, 46f, 0f, Mathf.Tau, 48, blue, 7f, true);
                DrawArc(call.At, 56f, 0f, Mathf.Tau, 48, new Color(Palette.CloudWhite, alpha * 0.8f), 2f, true);
                DrawLine(call.At - slash, call.At + slash, new Color(Palette.Navy, alpha), 13f, true);
                DrawLine(call.At - slash, call.At + slash, new Color(Palette.CloudWhite, alpha), 7f, true);
                break;
            default:
                // Wrong or nothing there: a small quiet cross, no ring.
                var tint = new Color(call.Verdict == CallVerdict.Wrong ? Palette.SignalRed : MapDraw.Dim, alpha * 0.9f);
                const float arm = 16f;
                DrawLine(call.At + new Vector2(-arm, -arm), call.At + new Vector2(arm, arm), tint, 5f, true);
                DrawLine(call.At + new Vector2(-arm, arm), call.At + new Vector2(arm, -arm), tint, 5f, true);
                break;
        }

        if (call.Points.Length == 0)
        {
            return;
        }

        // Beside the ring, not above it: zone names sit above.
        var rise = ReducedMotion ? 20f : 44f * EaseOut(call.Age / call.Life);
        var colour = call.Verdict is CallVerdict.Correct or CallVerdict.Adjacent ? Palette.Gold : Palette.SignalRed;
        // Past the ring; on the far right of the map, to the left instead.
        var side = call.At.X > 1700f ? -(RingRadius + 70f) : RingRadius + 70f;
        var at = call.At + new Vector2(side, -rise);
        MapDraw.Centred(this, at, call.Points, PointsSize, new Color(colour, alpha));
    }

    /// <summary>A ring closing on the spot with four ticks, then a check: the target is "locked".</summary>
    private void DrawLock(Vector2 at, Color colour, float settle)
    {
        var radius = Mathf.Lerp(RingRadius * 1.7f, RingRadius, settle);
        DrawArc(at, radius, 0f, Mathf.Tau, 64, colour, 5f, true);
        for (var i = 0; i < 4; i++)
        {
            var out_ = Vector2.Right.Rotated(i * Mathf.Pi / 2f);
            DrawLine(at + (out_ * (radius - 14f)), at + (out_ * (radius + 14f)), colour, 5f, true);
        }

        var check = at + new Vector2(RingRadius * 0.72f, -RingRadius * 0.72f);
        DrawCircle(check, 17f, new Color(Palette.Navy, colour.A));
        DrawLine(check + new Vector2(-9, 0), check + new Vector2(-3, 7), colour, 5f, true);
        DrawLine(check + new Vector2(-3, 7), check + new Vector2(10, -7), colour, 5f, true);
    }
}

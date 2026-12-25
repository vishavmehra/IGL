using System.Globalization;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Rules;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Stage;
using IGL.Game.Views;

namespace IGL.Game.Fx;

/// <summary>
/// Short visual reactions to calls, orders and fights: light on the ground of the table, with the
/// verdict glyphs and points drawn flat above it. Nothing blinks: every element appears once and fades.
/// </summary>
public sealed partial class ImpactFx : Control, IGameView
{
    // Display timing only, not game numbers. All of it ends inside the 2 s round summary.
    private const float CallSeconds = 1.1f;
    private const float MinorSeconds = 0.9f;
    private const float FriendlySeconds = 1.3f;
    private const float RingRadius = 0.66f;
    private const float RingScreen = 66f;
    private const int Capacity = 6;
    private const int PointsSize = 64;

    private struct CallMark
    {
        public CallVerdict Verdict;
        public Vector2 At; // plane
        public string Points;
        public bool PastBadge; // TOWER: names on both outer sides
        public float Age;
        public float Life;
    }

    private readonly CallMark[] _calls = new CallMark[Capacity];
    private readonly GroundFx.Disc[] _callRings = new GroundFx.Disc[Capacity];
    private int _used;
    private ArenaGraph? _arena;
    private SkyStage _stage = null!;

    /// <summary>Set from Settings: no shake, flashes or fast movement.</summary>
    public bool ReducedMotion { get; set; }

    private bool Idle => _used == 0 && _orderAge >= OrderSeconds && _fightAge >= FightSeconds;

    public void Bind(IGameHost host)
    {
        _arena = host.Arena;
        ZIndex = -1;
        MouseFilter = MouseFilterEnum.Ignore;
        _stage = SkyStage.Ensure(this);
        _stage.ReducedMotion = ReducedMotion;
        for (var i = 0; i < Capacity; i++)
        {
            _callRings[i] = _stage.Ground.NewDisc();
        }

        BuildOrder();
        BuildFight();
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
                StartFight(fight.Site, fight.DefendersWon, fight.Attackers);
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
        ShowCallRings();
        ShowOrder();
        ShowFight();
        QueueRedraw(); // the last one, when idle, wipes the canvas
        if (Idle)
        {
            SetProcess(false);
        }
    }

    public override void _Draw()
    {
        DrawOutcomeMark();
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
        ShowCallRings();
        ShowOrder();
        ShowFight();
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
            // Where a lone figure stands, so the ring frames what the player saw.
            At = ArenaLayout.ToGodot(RevealPoints.For(zone)[0]),
            Points = points,
            PastBadge = zone == ZoneId.TOWER,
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

    private Vector3 Ground(Vector2 plane, float lift) => SkyStage.To3D(plane, _stage.Table.HeightAt(plane) + lift);

    private void ShowCallRings()
    {
        for (var i = 0; i < Capacity; i++)
        {
            var ring = _callRings[i];
            if (i >= _used || _calls[i].Verdict is CallVerdict.Wrong or CallVerdict.NoTarget)
            {
                ring.Visible = false;
                continue;
            }

            var call = _calls[i];
            var settle = ReducedMotion ? 1f : EaseOut(call.Age / 0.22f);
            var start = call.Verdict == CallVerdict.Correct ? 1.8f : 1.3f;
            ring.Style(call.Verdict switch
            {
                CallVerdict.Correct => Palette.Mint,
                CallVerdict.Adjacent => Palette.Gold,
                _ => Palette.SkyBlue,
            }, 0.16f, call.Verdict == CallVerdict.Adjacent ? 12f : 0f, call.Verdict == CallVerdict.Correct ? 0.3f : 0f);
            ring.Show(Ground(call.At, 0.06f), RingRadius * Mathf.Lerp(start, 1f, settle), Fade(call.Age, call.Life));
        }
    }

    private void DrawCall(in CallMark call)
    {
        var alpha = Fade(call.Age, call.Life);
        var at = _stage.ScreenOf(call.At, 0.45f);
        // The count badge stands on the side towards the middle (EnemyView); marks go the other way.
        var outward = call.At.X > 960f ? 1f : -1f;
        switch (call.Verdict)
        {
            case CallVerdict.Correct:
                var check = at + new Vector2(outward * RingScreen * 0.95f, RingScreen * 0.55f);
                DrawCircle(check, 24f, new Color(Palette.Navy, alpha));
                DrawArc(check, 24f, 0f, Mathf.Tau, 32, new Color(Palette.Mint, alpha), 3f, true);
                DrawLine(check + new Vector2(-12, 1), check + new Vector2(-4, 10), new Color(Palette.Mint, alpha), 7f, true);
                DrawLine(check + new Vector2(-4, 10), check + new Vector2(13, -9), new Color(Palette.Mint, alpha), 7f, true);
                break;
            case CallVerdict.FriendlyFire:
                // A "not that one" sign in the friendly colour: a circle, struck through.
                var slash = new Vector2(1f, 1f).Normalized() * 46f;
                DrawArc(at, 46f, 0f, Mathf.Tau, 48, new Color(Palette.SkyBlue, alpha), 7f, true);
                DrawLine(at - slash, at + slash, new Color(Palette.Navy, alpha), 15f, true);
                DrawLine(at - slash, at + slash, new Color(Palette.CloudWhite, alpha), 8f, true);
                break;
            case CallVerdict.Wrong or CallVerdict.NoTarget:
                // Wrong or nothing there: a small quiet cross, no ring.
                var tint = new Color(call.Verdict == CallVerdict.Wrong ? Palette.SignalRed : MapDraw.Dim, alpha * 0.95f);
                const float arm = 20f;
                DrawLine(at + new Vector2(-arm, -arm), at + new Vector2(arm, arm), tint, 8f, true);
                DrawLine(at + new Vector2(-arm, arm), at + new Vector2(arm, -arm), tint, 8f, true);
                break;
        }

        if (call.Points.Length == 0)
        {
            return;
        }

        // Beside the figures, away from the badge; at a screen edge it goes above them instead.
        var rise = ReducedMotion ? 0f : -24f + (34f * EaseOut(call.Age / call.Life));
        var colour = call.Verdict is CallVerdict.Correct or CallVerdict.Adjacent ? Palette.Gold : Palette.SignalRed;
        var side = call.PastBadge ? -outward * (RingScreen + 265f) : outward * (RingScreen + 130f);
        var spot = at + new Vector2(side, -rise);
        if (spot.X is > 1855f or < 100f)
        {
            spot = at + new Vector2(0, -150f - rise);
        }

        MapDraw.Title(this, spot, call.Points, PointsSize, new Color(colour, alpha));
    }
}

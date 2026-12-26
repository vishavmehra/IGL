using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Audio;
using IGL.Game.Boot;
using IGL.Game.Speech;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>
/// The practice call of Briefing: the real table from the arena views, everything but the lane in question
/// dimmed, and one instruction at a time beside it. Core runs the steps; this only says what they are.
/// </summary>
public sealed partial class BriefingView : ScreenView
{
    private const float Column = 1060;     // the right-hand column, over the dimmed B side
    private const float Room = 800;        // its width
    private const float ActionY = 560;
    private const float FeedbackY = 776;
    private const double HeardSeconds = 4;
    private const double NudgeAfter = 0.35; // talking this long without the button
    private const double NudgeSeconds = 2.5;

    // Lights what the step is about; the rest of the table stays readable behind the ink.
    private const string Spot = """
        shader_type canvas_item;
        uniform vec2 centre = vec2(330.0, 400.0);
        uniform vec2 radius = vec2(300.0, 320.0);
        void fragment() {
            float d = length((UV * vec2(1920.0, 1080.0) - centre) / radius);
            // Darker still behind the words, so no zone name reads through them.
            float words = 0.86 * smoothstep(0.49, 0.57, UV.x);
            COLOR = vec4(0.039, 0.063, 0.133, max(0.62 * smoothstep(0.9, 1.35, d), words));
        }
        """;

    private readonly ShaderMaterial _spot = new() { Shader = new Shader { Code = Spot } };
    private PracticeStep _step;
    private string _heard = "";
    private string? _reply;
    private double _heardAt = -HeardSeconds;
    private double _nudgeAt = -NudgeSeconds;
    private double _loose;                  // seconds of speech without the button
    private bool _aimed;
    private bool _warmed;

    /// <summary>Null when there is no live microphone source.</summary>
    public IMicMonitor? Mic { get; init; }

    public override void _EnterTree() => VoiceLinePlayer.Started += OnLine;

    public override void _ExitTree() => VoiceLinePlayer.Started -= OnLine;

    public override void _Ready()
    {
        base._Ready();
        AddChild(new ColorRect
        {
            Size = new Vector2(ScreenKit.Width, ScreenKit.Height), ShowBehindParent = true,
            MouseFilter = MouseFilterEnum.Ignore, Material = _spot,
        });
    }

    public override void OnEvent(GameEvent e)
    {
        if (e is UtteranceHeard heard && Visible)
        {
            var raw = heard.Utterance.RawText;
            _heard = raw.Contains("unk") ? "" : raw.ToUpperInvariant();
            _heardAt = Shown;
        }
    }

    private void OnLine(string lineId)
    {
        if (Visible && Caption.IsTeammate(lineId))
        {
            _reply = lineId;
        }
    }

    protected override bool Owns(Phase phase) => phase == Phase.Briefing;

    protected override void Entered()
    {
        _step = PracticeStep.Call;
        _heard = "";
        _reply = null;
        _heardAt = -HeardSeconds;
        _nudgeAt = -NudgeSeconds;
        _loose = 0;
        _aimed = false;
    }

    protected override void Refreshed(SessionView view)
    {
        if (view.PracticeStep != _step)
        {
            _step = view.PracticeStep;
            _heard = "";
            _reply = null;
        }
    }

    public override void _Process(double delta)
    {
        if (!_warmed && View?.Phase == Phase.Attract)
        {
            Warm();
        }

        base._Process(delta);
        if (!Visible || View is not { } view || Host is not { } host)
        {
            return;
        }

        Aim(view, (float)delta);
        var loose = Mic is { Working: true, RoomTooLoud: false } mic && !view.KeyboardMode && !view.PracticeCompleted && !Held
            && mic.LevelDb > MicMeter.ThresholdDb(mic, host.Config);
        _loose = loose ? _loose + delta : 0;
        if (_loose >= NudgeAfter)
        {
            _nudgeAt = Shown;
        }
    }

    private static bool Held => Input.IsActionPressed(PlayerInput.Ptt);

    // The light covers the lane of the enemy, and in the second step the site it walks to as well.
    private void Aim(SessionView view, float delta)
    {
        if (SkyStage.Current is not { } stage)
        {
            return;
        }

        var lane = ArenaLayout.Zones[(int)ZoneId.A_LONG];
        var top = stage.ScreenOf(lane.Label, lane.Lift).Y - 60;
        var end = view.PracticeStep == PracticeStep.Call
            ? stage.ScreenOf(new Vector2(330, 540))
            : stage.ScreenOf(ArenaLayout.Zones[(int)ZoneId.A_SITE].Label, -0.42f) + new Vector2(0, 40);
        var centre = new Vector2((stage.ScreenOf(new Vector2(330, 330)).X + end.X) / 2, (top + end.Y) / 2);
        var radius = new Vector2(view.PracticeStep == PracticeStep.Call ? 260 : 350, ((end.Y - top) / 2) + 50);
        if (_aimed)
        {
            var weight = 1 - Mathf.Exp(-8 * delta);
            centre = ((Vector2)_spot.GetShaderParameter("centre")).Lerp(centre, weight);
            radius = ((Vector2)_spot.GetShaderParameter("radius")).Lerp(radius, weight);
        }

        _aimed = true;
        _spot.SetShaderParameter("centre", centre);
        _spot.SetShaderParameter("radius", radius);
    }

    // Glyphs and the shader are built when first drawn, so they are drawn once, unseen, on the start screen.
    private void Warm()
    {
        _warmed = true;
        var warm = new Node2D { Modulate = new Color(1, 1, 1, 0.004f) };
        var frames = 0;
        warm.Draw += () =>
        {
            foreach (var keys in new[] { false, true })
            {
                foreach (var step in new[] { PracticeStep.Call, PracticeStep.Order })
                {
                    Why(warm, step);
                    Action(warm, step, keys);
                    Success(warm, step, "A LONG");
                }
            }

            Feedback(warm, Strings.Get(Strings.UiSayAgain));
            if (++frames == 2)
            {
                warm.QueueFree();
            }
            else
            {
                Callable.From(warm.QueueRedraw).CallDeferred();
            }
        };
        warm.AddChild(new ColorRect { Size = new Vector2(8, 8), Material = _spot });
        GetParent().AddChild(warm);
    }

    protected override void Paint(Bridge.IGameHost host, SessionView view)
    {
        var step = view.PracticeStep;
        if (step == PracticeStep.Done)
        {
            return;
        }

        // Soft ink under the words, no panel: the table goes on behind them.
        ScreenKit.Glow(this, new Vector2(Column + 360, 540), new Vector2(1500, 1100), ScreenKit.Fade(Palette.Navy, 0.75f));
        // Top left: the top right belongs to the microphone notice.
        ScreenKit.Over(this, Strings.Get(Strings.UiPracticeTag), ScreenKit.Margin, 96, ScreenKit.Title, Palette.Gold, font: ScreenKit.Heavy);
        DrawThreat(step);
        if (view.PracticeCompleted)
        {
            var said = _heard.Length > 0 ? _heard
                : step == PracticeStep.Call ? Strings.Get("ZONE_" + ZoneId.A_LONG) : OrderId.ROTATE_A.ToString().Replace('_', ' ');
            Success(this, step, said);
            if (_reply is not null)
            {
                Caption.Draw(this, _reply, Column, FeedbackY + 60, Room);
            }

            return;
        }

        Why(this, step);
        Action(this, step, view.KeyboardMode);
        // While the microphone notice speaks, the practice says nothing about hearing the player.
        if (MicNotice.Up)
        {
            return;
        }

        if (Shown - _nudgeAt < NudgeSeconds)
        {
            Warning(Strings.Get(Strings.UiBriefPtt));
        }
        else if (Shown - _heardAt < HeardSeconds)
        {
            Feedback(this, _heard.Length == 0 ? Strings.Get(Strings.UiSayAgain)
                : Strings.Format(Strings.UiPracticeHeard, ("words", _heard)));
        }
    }

    private static void Why(CanvasItem to, PracticeStep step)
    {
        if (step == PracticeStep.Call)
        {
            ScreenKit.Over(to, Strings.Get(Strings.UiPracticeWhySee), Column, 290, 48, Palette.CloudWhite, Room);
            ScreenKit.Over(to, Strings.Get(Strings.UiPracticeWhyTell), Column, 368, ScreenKit.Title, Palette.Gold, Room, ScreenKit.Heavy);
        }
        else
        {
            ScreenKit.Over(to, Strings.Get(Strings.UiPracticeWhyOrder), Column, 340, 48, Palette.CloudWhite, Room);
        }
    }

    // One thing to do: the button (or the one key) and what to say (or nothing more).
    private void Action(CanvasItem to, PracticeStep step, bool keys)
    {
        bool call = step == PracticeStep.Call;
        const float words = Column + 200;
        var at = new Vector2(Column + 76, ActionY);
        if (keys)
        {
            bool down = Input.IsKeyPressed(call ? Key.Key1 : Key.Q);
            var cap = new Rect2(at - new Vector2(72, 72), new Vector2(144, 144));
            ScreenKit.Surface(to, cap, 1, 24, down ? Palette.Gold : Palette.ZoneOutline);
            ScreenKit.Over(to, call ? "1" : "Q", at.X, at.Y, ScreenKit.Head, down ? Palette.Navy : Palette.CloudWhite,
                140, ScreenKit.Heavy, HorizontalAlignment.Center);
            ScreenKit.Over(to, Strings.Get(call ? Strings.UiPracticeCallKeys : Strings.UiPracticeOrderKeys), words, ActionY,
                96, Palette.CloudWhite, Room - 200, ScreenKit.Heavy);
            return;
        }

        bool held = Held && ReferenceEquals(to, this);
        if (held)
        {
            ScreenKit.Glow(to, at, new Vector2(360, 360), ScreenKit.Fade(Palette.Gold, 0.55f));
        }

        Icons.TalkButton(to, at, held ? 80 : 66, Shown);
        if (held)
        {
            to.DrawArc(at, 96, 0, Mathf.Tau, 64, Palette.Gold, 8, true);
            Level(to, new Vector2(words, ActionY + 90));
        }

        ScreenKit.Over(to, Strings.Get(Strings.UiPracticeHold), words, ActionY - 70, ScreenKit.Label, Palette.SkyBlue, Room - 200);
        ScreenKit.Over(to, Strings.Get(call ? Strings.UiPracticeCall : Strings.UiPracticeOrder), words, ActionY + 6,
            ScreenKit.Head, Palette.CloudWhite, Room - 200, ScreenKit.Heavy);
    }

    // The proof the game hears them: bars that stand up with the voice.
    private void Level(CanvasItem to, Vector2 at)
    {
        var level = Mic is null ? 0 : Mathf.Clamp((MicMeter.Fraction(Mic.LevelDb) - 0.3f) / 0.6f, 0, 1);
        for (var i = 0; i < 24; i++)
        {
            var wave = Motion.Reduced ? 1 : 0.55f + (0.45f * Mathf.Abs(Mathf.Sin((float)(Shown * 9) + (i * 0.7f))));
            var height = 6 + (56 * level * wave);
            to.DrawRect(new Rect2(at.X + (i * 18), at.Y - (height / 2), 10, height), Palette.Gold);
        }
    }

    private static void Success(CanvasItem to, PracticeStep step, string said)
    {
        var mark = new Vector2(Column + 60, 420);
        to.DrawCircle(mark, 56, Palette.Mint);
        Icons.Check(to, mark, 30, Palette.Navy);
        ScreenKit.Over(to, said, Column + 150, 420, ScreenKit.Head, Palette.CloudWhite, Room - 150, ScreenKit.Heavy);
        bool call = step == PracticeStep.Call;
        ScreenKit.Over(to, Strings.Get(call ? Strings.UiPracticeMarked : Strings.UiPracticeMoving), Column, 560, 96,
            Palette.Mint, Room, ScreenKit.Heavy);
        if (!call)
        {
            ScreenKit.Over(to, Strings.Get(Strings.UiPracticeDone), Column, 660, ScreenKit.Title, Palette.CloudWhite, Room, ScreenKit.Heavy);
        }
    }

    private static void Feedback(CanvasItem to, string text) =>
        ScreenKit.Over(to, text, Column, FeedbackY, ScreenKit.Label, Palette.Dim, Room);

    private void Warning(string text)
    {
        var at = new Vector2(Column + 18, FeedbackY);
        DrawColoredPolygon(new[] { at + new Vector2(0, -18), at + new Vector2(20, 16), at + new Vector2(-20, 16) }, Palette.Gold);
        DrawRect(new Rect2(at.X - 3, at.Y - 8, 6, 14), Palette.Navy);
        DrawRect(new Rect2(at.X - 3, at.Y + 9, 6, 5), Palette.Navy);
        ScreenKit.Over(this, text, Column + 52, FeedbackY, ScreenKit.Label, Palette.Gold, Room - 52);
    }

    // Where the enemy is, and in the second step where it is going: shape and motion, not only red.
    private void DrawThreat(PracticeStep step)
    {
        if (SkyStage.Current is not { } stage)
        {
            return;
        }

        var spot = EnemyView.Spot(ZoneId.A_LONG, 0, 1);
        if (step == PracticeStep.Call)
        {
            var above = stage.ScreenOf(spot, 1.3f);
            var bob = Motion.Reduced ? 0 : Mathf.Abs(Mathf.Sin((float)Shown * Mathf.Pi)) * 12;
            Icons.Chevron(this, above - new Vector2(0, 92 + bob), 34, 1, Palette.SignalRed);
            return;
        }

        var from = stage.ScreenOf(spot + new Vector2(0, 70), 0.2f);
        var to = stage.ScreenOf(new Vector2(330, 660), 0.2f);
        var march = Motion.Reduced ? 0 : (float)(Shown * 0.8 % 1);
        Icons.Arrow(this, from, to, 12, Palette.SignalRed);
        DrawCircle(from.Lerp(to, march), 14, Palette.CloudWhite);
    }
}

using System;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Speech;

namespace IGL.Game.Views;

/// <summary>Player-facing level bar and "too loud" warnings.</summary>
public sealed partial class MicMeter : Control, IGameView
{
    // Player text lives here until Strings gets ids for it.
    private const string ClipText = "Too loud: move the mic away a little";
    private const string LoudRoomText = "Loud here! Speak close to the mic";
    private const string HearingText = "HEARING YOU";

    // Display range and ballistics only; no rule reads them. -70 dBFS is below a quiet headset.
    private const double BottomDb = -70;
    private const double FallDbPerSecond = 36;
    private const double RiseSeconds = 0.03;

    // Clipping is momentary; hold the words long enough to be read.
    private const double ClipHoldSeconds = 1.5;

    private const int Segments = 14;
    private const float Left = 1056;
    private const float CentreY = 882; // the HUD talk pill
    private const float Step = 16;

    private IMicMonitor? _mic;
    private IGameHost? _host;
    private Phase _phase = Phase.Attract;
    private bool _keyboard;
    private double _shownDb = BottomDb;
    private double _clipLeft;
    private int _drawn = -1;

    /// <summary>Null when there is no live microphone source.</summary>
    public void Setup(IMicMonitor? mic)
    {
        _mic = mic;
        QueueRedraw();
    }

    public void Bind(IGameHost host) => _host = host;

    public void OnEvent(GameEvent e)
    {
        if (e is ResetCompleted)
        {
            _clipLeft = 0;
            _shownDb = BottomDb;
            _drawn = -1;
            QueueRedraw();
        }
    }

    public void Refresh(SessionView view)
    {
        if (view.Phase != _phase || view.KeyboardMode != _keyboard)
        {
            _phase = view.Phase;
            _keyboard = view.KeyboardMode;
            _drawn = -1;
            QueueRedraw();
        }
    }

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 10; // the loud-room warning has to sit on the briefing and calibrate screens
    }

    public override void _Process(double delta)
    {
        int state = -1;
        if (_mic is not null && !_keyboard)
        {
            double level = Clamp(_mic.LevelDb);
            _shownDb = level > _shownDb
                ? _shownDb + ((level - _shownDb) * (1 - Math.Exp(-delta / RiseSeconds)))
                : Math.Max(level, _shownDb - (FallDbPerSecond * delta));
            _clipLeft = _mic.Clipping ? ClipHoldSeconds : Math.Max(0, _clipLeft - delta);

            // Everything that can change the picture, so an unchanged meter is not redrawn.
            state = (int)(Fraction(_shownDb) * Segments)
                | ((int)(Fraction(ThresholdDb(_mic, _host?.Config)) * Segments) << 8)
                | (Held ? 1 << 16 : 0)
                | (_clipLeft > 0 ? 1 << 17 : 0)
                | (_mic.RoomTooLoud ? 1 << 18 : 0);
        }

        if (state != _drawn)
        {
            _drawn = state;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_mic is null || _host is null || _keyboard)
        {
            return;
        }

        if (MapDraw.InMatch(_phase))
        {
            PaintMeter(_mic, _host.Config);
        }
        else if (_phase is Phase.Calibrate or Phase.Briefing && _mic.RoomTooLoud)
        {
            // In the gap both screens leave above their bottom panel.
            var box = new Rect2(560, 786, 800, 44);
            ScreenKit.Panel(this, box, Palette.Navy, Palette.Gold, 4, 14);
            WarningSign(new Vector2(600, 808), Palette.Gold);
            ScreenKit.Text(this, LoudRoomText, 980, 808, 34, Palette.CloudWhite, 700);
        }
    }

    /// <summary>Where a level sits on the shared meter scale, 0 to 1.</summary>
    internal static float Fraction(double db) => (float)((Clamp(db) - BottomDb) / -BottomDb);

    /// <summary>The level speech has to pass (voice-pipeline.md 4), shown so staff can aim above it.</summary>
    internal static double ThresholdDb(IMicMonitor mic, Balance? config)
    {
        if (config is null)
        {
            return 0;
        }

        double floor = Clamp(mic.FloorDb);
        double margin = floor > config.CalibrationLoudFloorDb ? config.VadLoudMarginDb : config.VadMarginDb;
        return Math.Min(0, floor + margin); // nothing is louder than full scale
    }

    // VERIFY IN GODOT: same "ptt" action the HUD pill reads.
    private static bool Held => Input.IsActionPressed("ptt");

    // Digital silence is -infinity and an unfinished reading may be NaN.
    private static double Clamp(double db) => double.IsNaN(db) ? BottomDb : Math.Clamp(db, BottomDb, 0);

    private void PaintMeter(IMicMonitor mic, Balance config)
    {
        bool held = Held;
        bool clipping = _clipLeft > 0;
        float height = held ? 40 : 22;
        var on = clipping ? Palette.SignalRed : held ? Palette.SkyBlue : ScreenKit.Fade(Palette.SkyBlue, 0.55f);
        var box = new Rect2(Left - 8, CentreY - (height / 2) - 6, (Segments * Step) + 12, height + 12);
        DrawRect(box, MapDraw.Panel);
        DrawRect(box, clipping ? Palette.SignalRed : held ? Palette.SkyBlue : MapDraw.Dim, false, held || clipping ? 4 : 2);

        int lit = (int)(Fraction(_shownDb) * Segments);
        for (int i = 0; i < Segments; i++)
        {
            var segment = new Rect2(Left + (i * Step), CentreY - (height / 2), 12, height);
            if (i < lit)
            {
                DrawRect(segment, on);
            }
            else
            {
                // A stub, so lit and unlit differ by height as well as colour.
                DrawRect(new Rect2(segment.Position.X, CentreY - 2, 12, 4), Palette.ZoneOutline);
            }
        }

        float mark = Left + (Fraction(ThresholdDb(mic, config)) * Segments * Step) - 2;
        DrawLine(new Vector2(mark, box.Position.Y - 6), new Vector2(mark, box.End.Y + 6), Palette.CloudWhite, 3);

        float words = box.End.X + 20;
        if (clipping)
        {
            WarningSign(new Vector2(words + 16, CentreY), Palette.SignalRed);
            MapDraw.Text(this, new Vector2(words + 44, CentreY + 11), ClipText, 30, Palette.CloudWhite);
        }
        else if (held && _shownDb > ThresholdDb(mic, config))
        {
            MapDraw.Text(this, new Vector2(words, CentreY + 11), HearingText, 30, Palette.SkyBlue);
        }
    }

    private void WarningSign(Vector2 centre, Color colour)
    {
        DrawColoredPolygon(new[] { centre + new Vector2(0, -17), centre + new Vector2(19, 15), centre + new Vector2(-19, 15) }, colour);
        DrawRect(new Rect2(centre.X - 2.5f, centre.Y - 7, 5, 12), Palette.Navy);
        DrawRect(new Rect2(centre.X - 2.5f, centre.Y + 8, 5, 5), Palette.Navy);
    }
}

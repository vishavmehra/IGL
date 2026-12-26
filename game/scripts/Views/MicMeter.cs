using System;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Boot;
using IGL.Game.Bridge;
using IGL.Game.Speech;

namespace IGL.Game.Views;

/// <summary>Player-facing level bar and "too loud" warnings.</summary>
public sealed partial class MicMeter : Control, IGameView
{
    // Display range and ballistics only; no rule reads them. -70 dBFS is below a quiet headset.
    private const double BottomDb = -70;
    private const double FallDbPerSecond = 36;
    private const double RiseSeconds = 0.03;

    // Clipping is momentary; hold the words long enough to be read.
    private const double ClipHoldSeconds = 1.5;

    private const int Segments = 14; // redraw granularity
    private const float WordsY = 1064; // under the HUD voice strip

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
            // The voice strip draws the wave; speech sits in the top half of the meter scale.
            HudView.MicLevel = Mathf.Clamp((Fraction(_shownDb) - 0.3f) / 0.6f, 0, 1);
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
            // The player is told too, not only staff: low on the calibrate text column, or right of the briefing button.
            bool calibrate = _phase == Phase.Calibrate;
            var at = calibrate ? new Vector2(ScreenKit.Margin, 760) : new Vector2(ScreenKit.Width - ScreenKit.Margin, 990);
            string text = Strings.Get(Strings.UiCalibrateLoud);
            float left = calibrate ? at.X : at.X - ScreenKit.Measure(ScreenKit.Bold, text, ScreenKit.Body) - 48;
            WarningSign(new Vector2(left + 16, at.Y), Palette.Gold);
            ScreenKit.Over(this, text, left + 48, at.Y, ScreenKit.Body, Palette.Gold);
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
    private static bool Held => Input.IsActionPressed(PlayerInput.Ptt);

    // Digital silence is -infinity and an unfinished reading may be NaN.
    private static double Clamp(double db) => double.IsNaN(db) ? BottomDb : Math.Clamp(db, BottomDb, 0);

    // The strip itself is the meter; this only adds the words about the level.
    private void PaintMeter(IMicMonitor mic, Balance config)
    {
        if (_clipLeft > 0)
        {
            float width = ScreenKit.Measure(ScreenKit.Bold, Strings.Get(Strings.UiMicClipping), ScreenKit.Small);
            WarningSign(new Vector2(960 - (width / 2) - 16, WordsY), Palette.SignalRed);
            ScreenKit.Over(this, Strings.Get(Strings.UiMicClipping), 976, WordsY, ScreenKit.Small, Palette.CloudWhite, 600, align: HorizontalAlignment.Center);
        }
        else if (Held && _shownDb > ThresholdDb(mic, config))
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiMicHearing), 960, WordsY, ScreenKit.Small, Palette.Gold, align: HorizontalAlignment.Center);
        }
    }

    private void WarningSign(Vector2 centre, Color colour)
    {
        DrawColoredPolygon(new[] { centre + new Vector2(0, -14), centre + new Vector2(16, 12), centre + new Vector2(-16, 12) }, colour);
        DrawRect(new Rect2(centre.X - 2, centre.Y - 6, 4, 10), Palette.Navy);
        DrawRect(new Rect2(centre.X - 2, centre.Y + 6, 4, 4), Palette.Navy);
    }
}

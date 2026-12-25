using System;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;
using IGL.Game.Speech;
using GodotInput = Godot.InputEvent;

namespace IGL.Game.Views;

/// <summary>
/// Staff mic test: level, floor, device and last heard text. A column down the right side, so the
/// staff key list (same Ctrl+Shift+M) stays readable beside it. It never takes focus.
/// </summary>
public sealed partial class MicPanel : Control, IGameView
{
    private const double ToastSeconds = 2.5;
    private const double ClipHoldSeconds = 1.5;
    private const double DevicePollSeconds = 0.5; // listing devices may allocate
    private const float Left = 1240;
    private const float Wide = 648;
    private const float Middle = Left + (Wide / 2);
    private const float BarLeft = Left + 30;
    private const float BarWide = Wide - 60;

    private IMicMonitor? _mic;
    private IGameHost? _host;
    private bool _open;
    private double _toastLeft;
    private double _clipLeft;
    private double _hiddenLeft;
    private double _pollLeft;

    private string _device = "";
    private string _position = "";
    private int _count;
    private string _nameFirst = "";
    private string _nameSecond = "";
    private int _levelDb = int.MinValue;
    private int _floorDb = int.MinValue;
    private int _speechDb = int.MinValue;
    private string _levelText = "";
    private string _floorText = "";
    private string _speechText = "";
    private string _heard = "";
    private string _heardText = "";

    /// <summary>Staff picked a microphone; the app saves it.</summary>
    public event Action<string>? DeviceChosen;

    public bool Open => _open;

    /// <summary>Null when there is no live microphone source.</summary>
    public void Setup(IMicMonitor? mic)
    {
        _mic = mic;
        _pollLeft = 0;
        QueueRedraw();
    }

    public void Bind(IGameHost host) => _host = host;

    public void OnEvent(GameEvent e)
    {
        if (e is ResetCompleted)
        {
            _open = false;
            _toastLeft = _clipLeft = _hiddenLeft = 0;
            QueueRedraw();
        }
    }

    public void Refresh(SessionView view)
    {
    }

    public void Toggle()
    {
        _open = !_open;
        _toastLeft = _hiddenLeft = 0;
        _pollLeft = 0;
        QueueRedraw();
    }

    public void NextDevice()
    {
        if (_mic is { } mic && mic.Devices is { Count: > 0 } devices)
        {
            int current = -1;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i] == mic.Device)
                {
                    current = i;
                }
            }

            string next = devices[(current + 1) % devices.Count];
            mic.SelectDevice(next);
            DeviceChosen?.Invoke(next);
            ShowDevice(next, (current + 1) % devices.Count, devices.Count);
            _pollLeft = DevicePollSeconds;
        }
        else
        {
            _pollLeft = 0;
        }

        _toastLeft = ToastSeconds;
        QueueRedraw();
    }

    public override void _Ready()
    {
        UiFactory.FullRect(this);
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 101; // above the staff key list
        // StaffOverlay marks Ctrl+Shift+M handled, so this must hear keys first: last child, first served.
        // VERIFY IN GODOT: _Input runs from the last sibling to the first.
        CallDeferred(CanvasItem.MethodName.MoveToFront);
    }

    public override void _Input(GodotInput @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, CtrlPressed: true, ShiftPressed: true } key)
        {
            return;
        }

        if (key.Keycode == Key.M)
        {
            // Left unhandled on purpose: the staff key list opens on the same press.
            Toggle();
        }
        else if (key.Keycode == Key.D)
        {
            NextDevice();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.L && _host is not null)
        {
            // Step aside so the whole "clear the board?" question can be read.
            _hiddenLeft = _host.Config.StaffConfirmSeconds;
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        if (_toastLeft > 0)
        {
            _toastLeft -= delta;
            if (_toastLeft <= 0)
            {
                QueueRedraw();
            }
        }

        if (_hiddenLeft > 0)
        {
            _hiddenLeft -= delta;
            QueueRedraw();
        }

        if (!_open && _toastLeft <= 0)
        {
            return;
        }

        _pollLeft -= delta;
        if (_pollLeft <= 0)
        {
            _pollLeft = DevicePollSeconds;
            PollDevice();
        }

        if (_open)
        {
            Read(delta);
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_open && _hiddenLeft <= 0)
        {
            PaintPanel();
        }
        else if (!_open && _toastLeft > 0)
        {
            PaintToast();
        }
    }

    private void PollDevice()
    {
        var devices = _mic?.Devices;
        int index = -1;
        for (int i = 0; i < (devices?.Count ?? 0); i++)
        {
            if (devices![i] == _mic!.Device)
            {
                index = i;
            }
        }

        ShowDevice(_mic?.Device ?? "", index, devices?.Count ?? 0);
        QueueRedraw();
    }

    private void ShowDevice(string device, int index, int count)
    {
        _count = count;
        string n = count.ToString(CultureInfo.InvariantCulture);
        _position = count == 0 ? Strings.Get(Strings.MicNoneListed)
            : index < 0 ? Strings.Format(Strings.MicNotListed, ("n", n))
            : Strings.Format(Strings.MicPosition, ("i", (index + 1).ToString(CultureInfo.InvariantCulture)), ("n", n));
        if (device == _device)
        {
            return;
        }

        _device = device;
        (_nameFirst, _nameSecond) = Wrap(device, 34, Wide - 50);
    }

    // Two lines at a readable size beat one line shrunk to nothing.
    private static (string, string) Wrap(string text, int size, float width)
    {
        if (ScreenKit.Measure(ScreenKit.Bold, text, size) <= width)
        {
            return (text, "");
        }

        int cut = text.Length - 1;
        while (cut > 1 && (text[cut] != ' ' || ScreenKit.Measure(ScreenKit.Bold, text[..cut], size) > width))
        {
            cut--;
        }

        if (cut <= 1)
        {
            return (text, "");
        }

        return (text[..cut], text[(cut + 1)..]);
    }

    private void Read(double delta)
    {
        if (_mic is null)
        {
            return;
        }

        _clipLeft = _mic.Clipping ? ClipHoldSeconds : Math.Max(0, _clipLeft - delta);
        Cache(ref _levelDb, ref _levelText, _mic.LevelDb, Strings.MicLevel);
        Cache(ref _floorDb, ref _floorText, _mic.FloorDb, Strings.MicRoom);
        Cache(ref _speechDb, ref _speechText, MicMeter.ThresholdDb(_mic, _host?.Config), Strings.MicSpeechAbove);
        if (_mic.LastHeard != _heard || _heardText.Length == 0)
        {
            _heard = _mic.LastHeard;
            _heardText = _heard.Length == 0 ? Strings.Get(Strings.MicNothingYet) : "\u201C" + _heard + "\u201D";
        }
    }

    private static void Cache(ref int shown, ref string text, double db, string id)
    {
        int value = double.IsFinite(db) ? (int)Math.Round(db) : -999;
        if (value != shown)
        {
            shown = value;
            string reading = value == -999 ? Strings.Get(Strings.MicSilent)
                : Strings.Format(Strings.MicDecibels, ("n", value.ToString(CultureInfo.InvariantCulture)));
            text = Strings.Format(id, ("db", reading));
        }
    }

    private void PaintToast()
    {
        ScreenKit.Panel(this, new Rect2(460, 130, 1000, 150), Palette.Navy, Palette.Gold, 5, 24);
        ScreenKit.Text(this, _count == 0 ? Strings.Get(Strings.MicNoneFound) : _position, 960, 175, 40, Palette.Gold, 950);
        ScreenKit.Text(this, _count == 0 ? Strings.Get(Strings.MicCheckPlug) : _device, 960, 235, 44, Palette.CloudWhite, 950);
    }

    private void PaintPanel()
    {
        ScreenKit.Panel(this, new Rect2(Left, 90, Wide, 740), Palette.Navy, Palette.SkyBlue, 5, 30);
        ScreenKit.Text(this, Strings.Get(Strings.MicTitle), Middle, 140, 54, Palette.Gold, Wide - 50, ScreenKit.Heavy);
        ScreenKit.Text(this, _position, Middle, 198, 30, Palette.Dim, Wide - 50);
        bool two = _nameSecond.Length > 0;
        ScreenKit.Text(this, _nameFirst, Middle, two ? 238 : 256, 34, Palette.CloudWhite, Wide - 50);
        if (two)
        {
            ScreenKit.Text(this, _nameSecond, Middle, 276, 34, Palette.CloudWhite, Wide - 50);
        }

        if (_mic is not null)
        {
            PaintLevel(_mic);
            ScreenKit.Text(this, Strings.Get(Strings.MicLastHeard), Middle, 510, 28, Palette.Dim);
            ScreenKit.Text(this, _heardText, Middle, 552, 42, Palette.CloudWhite, Wide - 50);
        }

        PaintStatus();
        ScreenKit.Text(this, Strings.Get(Strings.MicKeys), Middle, 800, ScreenKit.Small, Palette.Dim, Wide - 50);
    }

    private void PaintLevel(IMicMonitor mic)
    {
        var bar = new Rect2(BarLeft, 350, BarWide, 56);
        DrawRect(bar, Palette.ZoneOutline);
        double speech = MicMeter.ThresholdDb(mic, _host?.Config);
        bool above = mic.LevelDb > speech;
        var fill = _clipLeft > 0 ? Palette.SignalRed : above ? Palette.Mint : Palette.SkyBlue;
        DrawRect(new Rect2(bar.Position, new Vector2(BarWide * MicMeter.Fraction(mic.LevelDb), bar.Size.Y)), fill);
        DrawRect(bar, Palette.CloudWhite, false, 2);

        // Speech is labelled above the bar and the room below it, so the two never collide.
        float speechAt = BarLeft + (BarWide * MicMeter.Fraction(speech));
        DrawLine(new Vector2(speechAt, 332), new Vector2(speechAt, 410), Palette.Gold, 6);
        Label(_speechText, speechAt, 312, Palette.Gold);
        float floorAt = BarLeft + (BarWide * MicMeter.Fraction(mic.FloorDb));
        DrawColoredPolygon(new[] { new Vector2(floorAt, 406), new Vector2(floorAt + 11, 424), new Vector2(floorAt - 11, 424) }, Palette.CloudWhite);
        Label(_floorText, floorAt, 442, Palette.CloudWhite);
        ScreenKit.Text(this, _levelText, Middle, 476, 30, fill, Wide - 50);
    }

    private void Label(string text, float centre, float y, Color colour)
    {
        float half = ScreenKit.Measure(ScreenKit.Bold, text, 28) / 2;
        ScreenKit.Text(this, text, Mathf.Clamp(centre, BarLeft + half, BarLeft + BarWide - half), y, 28, colour);
    }

    private void PaintStatus()
    {
        float y = 612;
        if (_mic is null)
        {
            Warn(Strings.Get(Strings.MicNoneInMode), ref y);
        }
        else
        {
            if (_mic.Problem is { } problem)
            {
                Warn(problem, ref y);
            }
            else if (!_mic.Working)
            {
                Warn(Strings.Get(Strings.MicWaiting), ref y);
            }

            if (_mic.RoomTooLoud)
            {
                Warn(Strings.Get(Strings.MicRoomLoud), ref y);
            }

            if (_clipLeft > 0)
            {
                Warn(Strings.Get(Strings.MicClippingStaff), ref y);
            }
        }

        bool broken = _mic is null || _mic.Problem is not null || !_mic.Working;
        if (y == 612)
        {
            DrawPolyline(new Vector2[] { new(Middle - 138, 632), new(Middle - 124, 646), new(Middle - 98, 616) }, Palette.Mint, 8, true);
            ScreenKit.Text(this, Strings.Get(Strings.MicWorking), Middle + 30, 632, 34, Palette.Mint);
        }

        ScreenKit.Text(this, Strings.Get(broken ? Strings.MicCheckThen : Strings.MicHoldAndSay), Middle, 716, 32, Palette.CloudWhite, Wide - 50);
        ScreenKit.Text(this, Strings.Get(broken ? Strings.MicThenKey : Strings.MicSample), Middle, 758, 44, Palette.Gold, Wide - 50, ScreenKit.Heavy);
    }

    private void Warn(string text, ref float y)
    {
        var sign = new Vector2(Left + 40, y);
        DrawColoredPolygon(new[] { sign + new Vector2(0, -15), sign + new Vector2(17, 13), sign + new Vector2(-17, 13) }, Palette.SignalRed);
        DrawRect(new Rect2(sign.X - 2, sign.Y - 6, 4, 11), Palette.CloudWhite);
        DrawRect(new Rect2(sign.X - 2, sign.Y + 7, 4, 4), Palette.CloudWhite);
        ScreenKit.Text(this, text, Left + 72, y, 30, Palette.CloudWhite, Wide - 92, align: HorizontalAlignment.Left);
        y += 36;
    }
}

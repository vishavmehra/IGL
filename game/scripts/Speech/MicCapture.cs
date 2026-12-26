using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Config;
using IGL.Game.Speech.Signal;

namespace IGL.Game.Speech;

/// <summary>The microphone as mono samples at the device rate. Its bus is muted: we never play it live.</summary>
public sealed partial class MicCapture : Node, IAudioInput
{
    private const string BusName = "MicBus";
    private const string DefaultDevice = "Default";

    // Room for a long frame (scene load, window drag) before the engine starts discarding audio.
    private const float BufferSeconds = 2.0f;

    // Listing devices asks the operating system, so it is not done every frame.
    private const double ListSeconds = 2.0;

    // A dead stream (device pulled or switched) is reopened, but not so often that it never settles.
    private const double ReopenSeconds = 3.0;

    private AudioEffectCapture? _capture;
    private AudioStreamPlayer? _player;
    private readonly MicWatch _watch = new(Now());
    private MicFault _fault;
    private string _device = DefaultDevice;
    private string[] _devices = Array.Empty<string>();
    private double _listedAt = double.NegativeInfinity;
    private double _openedAt;
    private long _discarded;
    private float[] _mono = new float[8192];

    public double SampleRate => AudioServer.GetMixRate();

    public IReadOnlyList<string> Devices => ListDevices(force: false);

    public string Device => _device;

    /// <summary>No microphone, or no frames, or pure digital silence; null when audio arrives.</summary>
    public string? Problem => _fault switch
    {
        MicFault.NoDevice => Strings.Get(Strings.StaffMicNone),
        MicFault.NoFrames => Strings.Get(Strings.StaffMicNoFrames),
        MicFault.DigitalSilence => Strings.Get(Strings.StaffMicSilent),
        _ => null,
    };

    public override void _Ready()
    {
        // A bus left by an earlier instance still holds that instance's effect: start clean.
        int old = AudioServer.GetBusIndex(BusName);
        if (old >= 0) AudioServer.RemoveBus(old);

        AudioServer.AddBus();
        int bus = AudioServer.BusCount - 1;
        AudioServer.SetBusName(bus, BusName);
        // VERIFY IN GODOT: effects on a muted bus still receive the microphone (seen only in the spike).
        AudioServer.SetBusMute(bus, true);
        _capture = new AudioEffectCapture { BufferLength = BufferSeconds };
        AudioServer.AddBusEffect(bus, _capture);

        _player = new AudioStreamPlayer { Stream = new AudioStreamMicrophone(), Bus = BusName };
        AddChild(_player);
        Select(_device);
    }

    public override void _ExitTree()
    {
        _player?.Stop();
        int bus = AudioServer.GetBusIndex(BusName);
        // A replacement node may already own a new bus of the same name; leave that one alone.
        if (bus >= 0 && _capture != null && AudioServer.GetBusEffectCount(bus) > 0
            && AudioServer.GetBusEffect(bus, 0).GetInstanceId() == _capture.GetInstanceId())
            AudioServer.RemoveBus(bus);
        _capture = null;
    }

    /// <summary>Unknown names fall back to "Default".</summary>
    public void Select(string device)
    {
        string[] known = ListDevices(force: true);
        _device = Array.IndexOf(known, device) >= 0 ? device : DefaultDevice;
        // Before the node is in the tree there is nothing to open; _Ready applies the choice.
        if (_player == null || _capture == null) return;

        _player.Stop();
        AudioServer.InputDevice = _device;
        Open();
        Clear();
        _watch.Restart(_openedAt);
        _fault = MicFault.None;
    }

    /// <summary>Everything captured since the last call; empty when there is nothing.</summary>
    public ReadOnlySpan<float> Read()
    {
        if (_capture == null) return ReadOnlySpan<float>.Empty;

        double now = Now();
        ReportOverflow();

        int available = _capture.GetFramesAvailable();
        // VERIFY IN GODOT: after a device is unplugged these calls keep working and frames stop or turn to zero.
        Vector2[] stereo = available > 0 ? _capture.GetBuffer(available) : Array.Empty<Vector2>();
        // GetBuffer itself hands over a new array each time; only our own copy of it can be reused.
        if (stereo.Length > _mono.Length)
        {
            Array.Clear(_mono);
            _mono = new float[Math.Max(_mono.Length * 2, stereo.Length)];
        }

        var mono = _mono.AsSpan(0, stereo.Length);
        bool signal = false;
        for (int i = 0; i < mono.Length; i++)
        {
            Vector2 s = stereo[i];
            signal |= s.X != 0f || s.Y != 0f;
            mono[i] = (s.X + s.Y) * 0.5f;
        }

        Array.Clear(stereo);   // Godot's copy of the voice, not left for the garbage collector

        // The list is only re-read while something is wrong: that is when it can have changed.
        string[] known = _fault == MicFault.None ? _devices : ListDevices(force: false);
        _fault = _watch.Update(now, mono.Length, signal, HasNamedDevice(known));
        if (_fault == MicFault.NoFrames && now - _openedAt >= ReopenSeconds)
        {
            _player!.Stop();
            Open();
        }

        return mono;
    }

    /// <summary>Drops audio not yet read.</summary>
    public void Clear()
    {
        _capture?.ClearBuffer();
        Array.Clear(_mono);   // the last player's words must not outlive the session
    }

    private void Open()
    {
        // VERIFY IN GODOT: Stop then Play in one frame reopens the input, also after a device change.
        _player!.Play();
        _openedAt = Now();
    }

    private void ReportOverflow()
    {
        // VERIFY IN GODOT: a full buffer drops the newest frames, so what is left is still continuous.
        // It is therefore handed on as usual; only the gap after it is lost.
        long discarded = _capture!.GetDiscardedFrames();
        if (discarded > _discarded)
            GD.PushWarning($"Microphone buffer overflow: {discarded - _discarded} frames lost.");
        _discarded = discarded;
    }

    private string[] ListDevices(bool force)
    {
        double now = Now();
        if (force || now - _listedAt >= ListSeconds)
        {
            _devices = AudioServer.GetInputDeviceList();
            _listedAt = now;
        }

        return _devices;
    }

    private static bool HasNamedDevice(string[] devices)
    {
        foreach (string name in devices)
            if (name != DefaultDevice) return true;
        return false;
    }

    private static double Now() => Time.GetTicksUsec() / 1e6;
}

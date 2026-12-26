using System;
using System.Collections.Generic;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Core.Voice;
using IGL.Game.Bridge;
using IGL.Game.Speech.Engine;
using IGL.Game.Speech.Signal;
using IGL.Game.Speech.Vosk;
using InputEvent = IGL.Core.Session.InputEvent;   // Godot has its own InputEvent

namespace IGL.Game.Speech;

/// <summary>The live microphone and recogniser. Available turns false for good when either is missing.</summary>
public sealed partial class VoiceSpeechSource : Node, ISpeechSource, IMicMonitor
{
    private const string Model = "models/vosk-model-small-en-us-0.15";

    // Frames arrive every few milliseconds; a second without any means nothing is being heard.
    private const double AudioFreshSeconds = 1.0;

    private readonly DeviceRecovery _recovery = new();
    private IAudioInput _mic = null!;
    private DeafWatch _deaf = null!;
    private SpeechStartup _startup = null!;
    private SpeechWorker _worker = null!;
    private readonly LogicClock _clock = new(1.0 / 60);   // one tick of CoreHost
    private VoicePipeline _pipeline = null!;
    private ReplayAudioBuffer _buffer = null!;
    private ReplayAudioSource _replay = null!;
    private Resampler _resampler = null!;
    private string _micDevice = "";
    private double _rate;
    private double _heardAt = double.NegativeInfinity;
    private double _startedAt;
    private bool _readyLogged;
    private bool _sound;
    private double _soundAt;
    private long _samplesSinceOpen;
    private VoiceReason _loggedReason;
    private string? _loggedFault;
    private bool _failureLogged;
    private int _restartsLogged;
    private double _stallSeconds;
    private bool _modelMissing;

    /// <summary>Call once, before the node enters the tree. No input means the real microphone.</summary>
    public void Setup(Balance config, string micDevice, IAudioInput? input = null)
    {
        _mic = input ?? new MicCapture();
        _stallSeconds = config.WorkerStallSeconds;
        _startedAt = Now();
        _deaf = new DeafWatch(_startedAt);
        _startup = new SpeechStartup(_startedAt);
        _micDevice = micDevice;
        string path = ModelPath();
        _modelMissing = !DirAccess.DirExistsAbsolute(path);
        string grammar = Grammar.Json();
        // Run from the editor, the native library is in the build output, which nothing searches.
        string? libraries = OS.HasFeature("editor")
            ? ProjectSettings.GlobalizePath("res://.godot/mono/temp/bin/Debug")
            : null;

        // A missing model still gets a worker, which fails at once: the level meter keeps working.
        _worker = new SpeechWorker(
            _modelMissing
                ? () => throw new InvalidOperationException(Strings.Get(Strings.StaffModelMissing))
                : () => new VoskEngine(path, grammar, libraries),
            config);
        _buffer = new ReplayAudioBuffer(config.ReplayBufferSeconds);
        _pipeline = new VoicePipeline(config, _worker, _buffer);
        _replay = new ReplayAudioSource(_buffer);
        if (_mic is Node node)
        {
            AddChild(node);
        }
    }

    // The microphone child is ready before this runs, so it can be opened here.
    public override void _Ready()
    {
        _mic.Select(_micDevice);
        ResetResampler();
        _soundAt = Now();
        // VERIFY IN GODOT: the input device's own rate; a Bluetooth headset may differ from the mix rate.
        GD.Print($"Microphone mix rate: {_rate} Hz, input rate: {AudioServer.GetInputMixRate()} Hz, input: {InputLabel()}");
    }

    public override void _Process(double delta)
    {
        if (_mic.SampleRate != _rate)
        {
            ResetResampler();
        }

#if DEBUG
        var began = Time.GetTicksUsec();
#endif
        Pump();
        double now = Now();
        _pipeline.Update(now);
        WatchDevice(now);
        LogChanges();
        if (_worker.Restarts > _restartsLogged)
        {
            _restartsLogged = _worker.Restarts;
            GD.PushWarning($"Speech worker stalled over {_stallSeconds} s and was restarted ({_restartsLogged} so far)");
        }
        _startup.Update(now, _worker.State == WorkerState.Ready);
        if (!_readyLogged && _worker.State == WorkerState.Ready)
        {
            _readyLogged = true;
            GD.Print($"Speech ready after {now - _startedAt:F1} s");
        }
        else if (!_failureLogged && _worker.State == WorkerState.Failed)
        {
            _failureLogged = true;
            GD.PushWarning($"Speech failed after {now - _startedAt:F1} s: {_worker.Problem}");
        }
#if DEBUG
        WorstFrameMs = Math.Max(WorstFrameMs, (Time.GetTicksUsec() - began) / 1000.0);
#endif
    }

    public override void _ExitTree()
    {
        _pipeline.Flush();
        _replay.Clear();
        _worker.Dispose();   // joins with a time limit, so quitting cannot hang on the recogniser
    }

    public bool Available => Unavailable == VoiceReason.None;

    public VoiceReason Unavailable =>
        _modelMissing ? VoiceReason.ModelMissing
        : _worker.State == WorkerState.Failed ? VoiceReason.WorkerFailed
        : _startup.GaveUp ? VoiceReason.StartupGaveUp
        : _recovery.Gone ? VoiceReason.DeviceGone
        : _deaf.Deaf ? VoiceReason.Deaf
        : VoiceReason.None;

    public double SilentSeconds => Now() - _soundAt;

    public bool Loading => Available && _startup.Loading;

    public int AssumedOnsets => _pipeline.AssumedOnsets;

    public IReplayAudioSource? Replay => _replay;

    /// <summary>The speech model folder is absent, which staff fix differently from a missing microphone.</summary>
    public bool ModelMissing => _modelMissing;

    /// <summary>Given up waiting for the model, which may still arrive: not a microphone fault.</summary>
    public bool SlowLoad => _startup.GaveUp && _worker.State != WorkerState.Failed;

    public bool Working => Available && _worker.State == WorkerState.Ready && _mic.Problem is null
                           && Now() - _heardAt <= AudioFreshSeconds;

    public string? Problem =>
        _modelMissing ? Strings.Get(Strings.StaffModelMissing)
        : _worker.State == WorkerState.Failed ? _worker.Problem ?? Strings.Get(Strings.StaffSpeechFailed)
        : _mic.Problem ?? (_recovery.Gone ? Strings.Get(Strings.StaffMicLost) : null);

    public string Device => _mic.Device;

    public IReadOnlyList<string> Devices => _mic.Devices;

    public double LevelDb => _pipeline.LevelDb;

    public double FloorDb => _pipeline.FloorDb;

    public bool Clipping => _pipeline.Clipping;

    public bool RoomTooLoud => _pipeline.RoomTooLoud;

    public string LastHeard { get; private set; } = "";

    public void SelectDevice(string device)
    {
        _micDevice = device;
        _mic.Select(device);
        _deaf.Restart(Now());
        _samplesSinceOpen = 0;
        ResetResampler();
        _heardAt = double.NegativeInfinity;
    }

    // What is still in the capture buffer was said before the button moved, so it goes in first.
    public void SetTalking(bool talking)
    {
        Pump();
        _pipeline.SetTalking(talking, Now());
    }

    public void RestartCalibration()
    {
        Pump();   // audio from before this moment must not count towards the new measurement
        _pipeline.StartCalibration();
    }

    public void Flush()
    {
        _mic.Clear();
        _resampler?.Reset();
        _clock.Clear();   // the logic clock restarts on reset
        _pipeline.Flush();
        _replay.Clear();
        LastHeard = "";
    }

    public bool TryDequeue(out Func<double, InputEvent>? make)
    {
        make = null;
        if (!_pipeline.TryDequeue(out var heard))
        {
            return false;
        }

        switch (heard)
        {
            case OnsetHeard onset:
                make = at => new SpeechOnset(LogicTime(at, onset.At));
                break;
            case PhraseHeard phrase:
                LastHeard = phrase.Text;
                make = at =>
                {
                    // Core's CallRecord.OnsetAt is this exact value, so the replay is found by it.
                    double onsetAt = LogicTime(at, phrase.OnsetAt);
                    _replay.Link(onsetAt, phrase.Utterance);
                    return new SpeechFinal(at, onsetAt, phrase.Text, phrase.Confidence);
                };
                break;
            case Calibrated calibrated:
                make = at => new CalibrationDone(at, (float)calibrated.FloorDb);
                break;
        }

        return make is not null;
    }

    public void Ticked(double wall, double logic) => _clock.Add(wall, logic);

    // Core's clock runs apart from the wall clock and drops time on a stall, so the event is looked up.
    private double LogicTime(double at, double eventWall) => Math.Clamp(_clock.At(eventWall) ?? at, 0, at);

    private static double Now() => Time.GetTicksUsec() / 1e6;

    // An exported build cannot hand Vosk a path inside the package, so the model ships beside the executable.
    private static string ModelPath() => OS.HasFeature("editor")
        ? ProjectSettings.GlobalizePath("res://" + Model)
        : OS.GetExecutablePath().GetBaseDir().PathJoin(Model);

    private void ResetResampler()
    {
        _rate = _mic.SampleRate;
        _resampler?.Reset();   // wipes the audio the old one still holds
        _resampler = new Resampler(_rate);
    }

    private void Pump()
    {
        // Before _Ready there is no resampler and nothing has been captured.
        if (_resampler is null)
        {
            return;
        }

        ReadOnlySpan<float> mono = _mic.Read();
        bool sound = mono.IndexOfAnyExcept(0f) >= 0;
        _sound |= sound;
        _samplesSinceOpen += mono.Length;
        if (sound)
        {
            _soundAt = Now();
        }

        if (mono.Length == 0)
        {
            return;
        }

        double now = Now();
        _heardAt = now;
        ReadOnlySpan<short> pcm = _resampler.PushReused(mono);
        if (pcm.Length > 0)
        {
            _pipeline.PushAudio(pcm, now);
        }
    }

    // Device names can hold a person's name, so only the place in the list is ever logged.
    private string InputLabel()
    {
        var devices = _mic.Devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] == _mic.Device && _mic.Device != "Default")
            {
                return $"device {i} of {devices.Count}";
            }
        }

        return $"Default of {devices.Count} listed";
    }

    // Changes only. No audio, no words, no device names: the fault texts are fixed strings.
    private void LogChanges()
    {
        var fault = _mic.Problem;
        if (fault != _loggedFault)
        {
            _loggedFault = fault;
            GD.Print($"Mic: {fault ?? "frames arriving"} ({InputLabel()})");
        }

        var reason = Unavailable;
        if (reason == _loggedReason)
        {
            return;
        }

        _loggedReason = reason;
        GD.Print(reason == VoiceReason.None
            ? $"Voice available again ({InputLabel()})"
            : $"Voice unavailable: {reason} ({InputLabel()}, {_samplesSinceOpen} samples since the input was opened)");
    }

    // Silence can clear by itself and only shows in Problem; having no input device at all ends voice.
    private void WatchDevice(double now)
    {
        bool anyNamed = false;
        bool wanted = _micDevice is "" or "Default";
        foreach (var name in _mic.Devices)
        {
            anyNamed |= name != "Default";   // "Default" is listed even with nothing plugged in
            wanted |= name == _micDevice;
        }

        bool retry = _deaf.Update(now, _sound);
        _sound = false;
        if (_recovery.Update(now, _mic.Problem is not null, anyNamed, wanted) || retry)
        {
            if (retry)
            {
                GD.Print($"Mic reopened after silence ({InputLabel()}, {_samplesSinceOpen} samples since the last open, all zero or none lately)");
            }

            _mic.Select(_micDevice);
            _samplesSinceOpen = 0;
            ResetResampler();
        }
    }
#if DEBUG

    /// <summary>Longest main-thread cost of one frame of voice, for the automatic player.</summary>
    public double WorstFrameMs { get; set; }

    /// <summary>Non-zero samples still held for the replay.</summary>
    public int BufferedSamples
    {
        get
        {
            int held = 0;
            foreach (short sample in _buffer.Storage)
            {
                held += sample != 0 ? 1 : 0;
            }

            return held;
        }
    }
#endif
}

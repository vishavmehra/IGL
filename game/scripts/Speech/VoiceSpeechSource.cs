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

    // Voice off is permanent, so a device list that is briefly empty (start-up, replug) must not decide it.
    private const double NoDeviceSeconds = 3.0;

    // Frames arrive every few milliseconds; a second without any means nothing is being heard.
    private const double AudioFreshSeconds = 1.0;

    private const string ModelMissingText = "Speech model not found. Fetch the model, then restart the game.";
    private const string EngineFailedText = "Speech recognition failed. Restart the game.";
    private const string DeviceLostText = "Voice is off: no microphone was found. Plug it in and restart the game.";

    private readonly MicCapture _mic = new();
    private SpeechWorker _worker = null!;
    private VoicePipeline _pipeline = null!;
    private ReplayAudioBuffer _buffer = null!;
    private ReplayAudioSource _replay = null!;
    private Resampler _resampler = null!;
    private string _micDevice = "";
    private double _rate;
    private double _heardAt = double.NegativeInfinity;
    private double? _noDeviceSince;
    private bool _noDevice;
    private bool _modelMissing;

    /// <summary>Call once, before the node enters the tree.</summary>
    public void Setup(Balance config, string micDevice)
    {
        _micDevice = micDevice;
        string path = ModelPath();
        _modelMissing = !DirAccess.DirExistsAbsolute(path);
        string grammar = Grammar.Json();

        // A missing model still gets a worker, which fails at once: the level meter keeps working.
        _worker = new SpeechWorker(
            _modelMissing
                ? () => throw new InvalidOperationException(ModelMissingText)
                : () => new VoskEngine(path, grammar),
            config);
        _buffer = new ReplayAudioBuffer(config.ReplayBufferSeconds);
        _pipeline = new VoicePipeline(config, _worker, _buffer);
        _replay = new ReplayAudioSource(_buffer);
        AddChild(_mic);
    }

    // The microphone child is ready before this runs, so it can be opened here.
    public override void _Ready()
    {
        _mic.Select(_micDevice);
        ResetResampler();
    }

    public override void _Process(double delta)
    {
        if (_mic.SampleRate != _rate)
        {
            ResetResampler();
        }

        Pump();
        double now = Now();
        _pipeline.Update(now);
        _worker.Watch(now);
        WatchDevice(now);
    }

    public override void _ExitTree()
    {
        _pipeline.Flush();
        _replay.Clear();
        _worker.Dispose();   // joins with a time limit, so quitting cannot hang on the recogniser
    }

    public bool Available => !_modelMissing && !_noDevice && _worker.State != WorkerState.Failed;

    public IReplayAudioSource? Replay => _replay;

    /// <summary>The speech model folder is absent, which staff fix differently from a missing microphone.</summary>
    public bool ModelMissing => _modelMissing;

    public bool Working => Available && _worker.State == WorkerState.Ready && _mic.Problem is null
                           && Now() - _heardAt <= AudioFreshSeconds;

    public string? Problem =>
        _modelMissing ? ModelMissingText
        : _worker.State == WorkerState.Failed ? _worker.Problem ?? EngineFailedText
        : _mic.Problem ?? (_noDevice ? DeviceLostText : null);

    public string Device => _mic.Device;

    public IReadOnlyList<string> Devices => _mic.Devices;

    public double LevelDb => _pipeline.LevelDb;

    public double FloorDb => _pipeline.FloorDb;

    public bool Clipping => _pipeline.Clipping;

    public bool RoomTooLoud => _pipeline.RoomTooLoud;

    public string LastHeard { get; private set; } = "";

    public void SelectDevice(string device)
    {
        _mic.Select(device);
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

    // Core's clock restarts on reset and runs apart from the wall clock: only the event's age carries over.
    private static double LogicTime(double at, double eventWall) =>
        Math.Max(0, Math.Min(at, at - (Now() - eventWall)));

    private static double Now() => Time.GetTicksUsec() / 1e6;

    // An exported build cannot hand Vosk a path inside the package, so the model ships beside the executable.
    private static string ModelPath() => OS.HasFeature("editor")
        ? ProjectSettings.GlobalizePath("res://" + Model)
        : OS.GetExecutablePath().GetBaseDir().PathJoin(Model);

    private void ResetResampler()
    {
        _rate = _mic.SampleRate;
        _resampler = new Resampler(_rate);
    }

    private void Pump()
    {
        // Before _Ready there is no resampler and nothing has been captured.
        if (_resampler is null)
        {
            return;
        }

        float[] mono = _mic.Read();
        if (mono.Length == 0)
        {
            return;
        }

        double now = Now();
        _heardAt = now;
        short[] pcm = _resampler.Push(mono);
        if (pcm.Length > 0)
        {
            _pipeline.PushAudio(pcm, now);
        }
    }

    // Silence can clear by itself and only shows in Problem; having no input device at all ends voice.
    private void WatchDevice(double now)
    {
        if (_mic.Problem is null || HasNamedDevice())
        {
            _noDeviceSince = null;
            return;
        }

        _noDeviceSince ??= now;
        _noDevice |= now - _noDeviceSince >= NoDeviceSeconds;
    }

    // "Default" is listed even with nothing plugged in.
    private bool HasNamedDevice()
    {
        foreach (var name in _mic.Devices)
        {
            if (name != "Default")
            {
                return true;
            }
        }

        return false;
    }
}

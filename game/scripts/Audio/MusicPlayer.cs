using System;
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Audio;

/// <summary>Quiet background music; silent while the microphone calibrates.</summary>
public sealed partial class MusicPlayer : Node, IGameView
{
    private const string PadPath = "res://audio/music/s07_ambient_pad.wav";
    private const string TensionPath = "res://audio/music/s11_tension_layer.wav";
    private const float DuckGain = 0.16f;   // about -16 dB: barely there while the player talks
    private const float DuckDownSeconds = 0.08f;
    private const float DuckUpSeconds = 0.4f;   // a slow return does not startle between two calls
    private const float FadeSeconds = 1.2f;
    private const float SilenceDb = -80f;

    private readonly Layer _pad = new();
    private readonly Layer _tension = new();
    private float _duck = 1f;
    private bool _ducked;
    private bool _running;

    public void SetDucked(bool ducked) => _ducked = ducked;

    public void Bind(IGameHost host)
    {
        Load(_pad, PadPath);
        Load(_tension, TensionPath);
    }

    public void OnEvent(GameEvent e)
    {
    }

    public void Refresh(SessionView view)
    {
        // Gains are linear shares of the level baked into the files.
        (float pad, float tension) = view.Phase switch
        {
            Phase.Attract => (1f, 0f),
            Phase.Briefing => (0.6f, 0f),
            Phase.RoundIntro => (0.5f, 0.5f),
            Phase.RoundLive => (0.45f, 0.8f),
            Phase.RoundResolve => (0.45f, 0.3f),   // room for the win or lose sting
            Phase.Result => (0.4f, 0f),
            Phase.Replay => (0.1f, 0f),            // the player's own voice is the show
            Phase.Initials or Phase.LeaderboardShow or Phase.Reset => (0.6f, 0f),
            _ => (0f, 0f),
        };

        // A fade would still be audible while the room is measured, so calibration stops at once.
        if (view.Phase == Phase.Calibrate)
        {
            Stop();
            return;
        }

        if (!_running)
        {
            Start();
        }

        _pad.Target = pad;
        _tension.Target = tension;
    }

    public override void _Process(double delta)
    {
        float step = (float)delta;
        _duck = Mathf.MoveToward(_duck, _ducked ? DuckGain : 1f,
            step * (1f - DuckGain) / (_ducked ? DuckDownSeconds : DuckUpSeconds));
        Apply(_pad, step);
        Apply(_tension, step);
    }

    // Both start in the same frame and the loop lengths divide, so the beat stays in place.
    private void Start()
    {
        _running = true;
        _pad.Player?.Play();
        _tension.Player?.Play();
    }

    private void Stop()
    {
        _running = false;
        foreach (var layer in new[] { _pad, _tension })
        {
            layer.Player?.Stop();
            layer.Gain = 0f;
            layer.Target = 0f;
        }
    }

    private void Apply(Layer layer, float step)
    {
        layer.Gain = Mathf.MoveToward(layer.Gain, layer.Target, step / FadeSeconds);
        if (layer.Player is { } player)
        {
            player.VolumeDb = Math.Max(SilenceDb, Mathf.LinearToDb(layer.Gain * _duck));
        }
    }

    private void Load(Layer layer, string path)
    {
        if (!ResourceLoader.Exists(path))
        {
            return;
        }

        var stream = GD.Load<AudioStream>(path);

        // The committed .import asks for a loop; this covers a re-import that lost the setting.
        // VERIFY IN GODOT EXPORT: both layers loop without a gap (not run; edit/loop_mode=2 is taken to mean Forward).
        if (stream is AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Disabled } wav)
        {
            wav.LoopBegin = 0;
            wav.LoopEnd = (int)Math.Round(wav.GetLength() * wav.MixRate);
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        }

        layer.Player = new AudioStreamPlayer { Stream = stream, VolumeDb = SilenceDb };
        AddChild(layer.Player);
    }

    private sealed class Layer
    {
        public AudioStreamPlayer? Player;
        public float Gain;
        public float Target;
    }
}

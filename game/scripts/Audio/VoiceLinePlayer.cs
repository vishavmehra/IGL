using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Audio;

/// <summary>Plays the line Core asks for. A missing WAV is silent; the caption still shows.</summary>
public sealed partial class VoiceLinePlayer : Node, IGameView
{
    private const string Folder = "res://audio/voice/";

    private readonly Dictionary<string, AudioStream> _lines = new();
    private readonly Dictionary<string, VoiceEvent> _events = VoiceLines.All.ToDictionary(l => l.Id, l => l.Event);
    private readonly AudioStreamPlayer _player = new();
    private readonly LineQueue _queue = new();

    /// <summary>A line really started (heard or, with no recording, captioned only). Views caption from this.</summary>
    public static event System.Action<string>? Started;

    private static double Now => Time.GetTicksUsec() / 1e6;

    public override void _Ready() => AddChild(_player);

    public override void _Process(double delta) => Play(_queue.Update(Now));

    /// <summary>Follows the talk button: teammates must not be heard by the microphone.</summary>
    public void SetDucked(bool ducked)
    {
        if (_queue.SetDucked(ducked, Now))
        {
            _player.Stop();
        }
    }

    public void Bind(IGameHost host)
    {
        // VERIFY IN GODOT EXPORT: the preset must include *.json or the manifest is not packed.
        var text = FileAccess.GetFileAsString(Folder + "voice_manifest.json");
        if (text.Length == 0)
        {
            return;
        }

        using var manifest = JsonDocument.Parse(text);
        foreach (var line in manifest.RootElement.GetProperty("lines").EnumerateArray())
        {
            var path = Folder + line.GetProperty("file").GetString();
            if (ResourceLoader.Exists(path))
            {
                _lines[line.GetProperty("id").GetString()!] = GD.Load<AudioStream>(path);
            }
        }
    }

    public void OnEvent(GameEvent e)
    {
        switch (e)
        {
            // A line with no recording takes no time in the queue, so it cannot block an audible one.
            case VoiceLineRequested request when _events.TryGetValue(request.LineId, out var kind):
                var seconds = _lines.TryGetValue(request.LineId, out var stream) ? stream.GetLength() : 0;
                Play(_queue.Offer(request.LineId, kind, seconds, Now));
                break;
            case ResetCompleted:
                _queue.Reset();
                _player.Stop();
                break;
            case PhaseChanged change:
                // Leaving attract cuts the commander off: calibration needs a quiet room.
                if (change.From == Phase.Attract)
                {
                    _queue.Stop();
                    _player.Stop();
                }

                _queue.SetMuted(change.To == Phase.Calibrate);
                if (change.To == Phase.Calibrate)
                {
                    _player.Stop();
                }

                break;
        }
    }

    private void Play(string? lineId)
    {
        if (lineId is null)
        {
            return;
        }

        _player.Stop();
        if (_lines.TryGetValue(lineId, out var stream))
        {
            _player.Stream = stream;
            _player.Play();
        }

        Started?.Invoke(lineId);
    }

    public void Refresh(SessionView view)
    {
    }
}

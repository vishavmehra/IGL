using System.Collections.Generic;
using System.Text.Json;
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Audio;

/// <summary>Plays the line Core asks for. A missing WAV is silent; the caption still shows.</summary>
public sealed partial class VoiceLinePlayer : Node, IGameView
{
    private const string Folder = "res://audio/voice/";

    private readonly Dictionary<string, AudioStream> _lines = new();
    private readonly AudioStreamPlayer _player = new();

    public override void _Ready() => AddChild(_player);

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
        if (e is VoiceLineRequested request && _lines.TryGetValue(request.LineId, out var stream))
        {
            _player.Stream = stream;   // newest line wins: stale chatter is worse than a cut word
            _player.Play();
        }
        // Leaving attract cuts the commander off: calibration needs a quiet room.
        else if (e is ResetCompleted or PhaseChanged { From: Phase.Attract })
        {
            _player.Stop();
        }
    }

    public void Refresh(SessionView view)
    {
    }
}

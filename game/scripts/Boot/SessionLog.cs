using System;
using System.IO;
using System.Text;
using Godot;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Boot;

/// <summary>One line per session in user://sessions.log. No audio, no text heard, no initials.</summary>
public sealed partial class SessionLog : Node, IGameView
{
    // technical-doc 7.5: rotated at 5 MB. A storage limit, not a game number, so not in Balance.
    private const long MaxBytes = 5 * 1024 * 1024;

    private readonly SessionSummary _summary = new(() => DateTimeOffset.Now);
    private bool _reported;

    /// <summary>Inside user://. Tests and the automatic player point it elsewhere.</summary>
    public string FileName { get; set; } = "sessions.log";

    public void Bind(IGameHost host) => _summary.AssumedOnsets = () => host.AssumedOnsets;

    public void OnEvent(GameEvent e) => Write(_summary.Observe(e));

    public void Refresh(SessionView view) => _summary.Observe(view);

    // Quitting gets no further tick, so the play in progress is written here.
    public override void _ExitTree() => Write(_summary.Close());   // VERIFY IN GODOT: runs on SceneTree.Quit

    // Synchronous on purpose: a few hundred bytes once per session, when nothing is moving.
    private void Write(string? line)
    {
        if (line is null)
        {
            return;
        }

        try
        {
            var path = ProjectSettings.GlobalizePath("user://" + FileName);
            Rotate(path);
            using var file = new FileStream(path, FileMode.OpenOrCreate, System.IO.FileAccess.ReadWrite);
            if (file.Length > 0)
            {
                file.Seek(-1, SeekOrigin.End);
                if (file.ReadByte() != '\n')
                {
                    file.WriteByte((byte)'\n');   // a line cut off by power loss must not eat this one
                }
            }

            file.Write(Encoding.UTF8.GetBytes(line + "\n"));
        }
        catch (Exception e)
        {
            Report(e);
        }
    }

    // Its own catch: a locked old file must not stop today's lines being written.
    private void Rotate(string path)
    {
        try
        {
            var current = new FileInfo(path);
            if (current.Exists && current.Length >= MaxBytes)
            {
                current.MoveTo(Path.ChangeExtension(path, ".old.log"), overwrite: true);
            }
        }
        catch (Exception e)
        {
            Report(e);
        }
    }

    private void Report(Exception e)
    {
        if (!_reported)
        {
            _reported = true;
            GD.PushWarning($"Session log not written normally: {e.Message}");
        }
    }
}

#if DEBUG
using System.Collections.Generic;
using System.Linq;
using Godot;
using IGL.Game.Board;

namespace IGL.Game.Dev;

/// <summary>One PNG per kind of moment, taken a little after it so the screen has caught up.</summary>
public sealed partial class Shots : Node
{
    private readonly HashSet<string> _taken = new();
    private readonly List<(string Tag, double Left, string Note)> _due = new();

    public string Folder { get; set; } = "";

    public string Prefix { get; set; } = "";

    public void Request(string tag, double delay, string note = "")
    {
        if (Folder.Length > 0 && _taken.Add(tag))
        {
            _due.Add((tag, delay, note));
        }
    }

    public override void _Process(double delta)
    {
        for (var i = _due.Count - 1; i >= 0; i--)
        {
            var (tag, left, note) = _due[i];
            if (left > delta)
            {
                _due[i] = (tag, left - delta, note);
                continue;
            }

            _due.RemoveAt(i);
            Capture(tag, note);
        }
    }

    private async void Capture(string tag, string note)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = Folder + "/play_" + Prefix + tag + ".png";
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"SHOT {tag} {error} {note}");

        var board = GetParent().GetChildren().OfType<LeaderboardWindow>().FirstOrDefault();
        if (board is { Visible: true } && (tag.StartsWith("phase_", System.StringComparison.Ordinal)))
        {
            board.GetTexture().GetImage().SavePng(Folder + "/play_" + Prefix + "board_" + tag + ".png");
        }
    }
}
#endif

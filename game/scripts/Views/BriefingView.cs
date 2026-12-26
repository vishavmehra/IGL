using System.Collections.Generic;
using Godot;
using IGL.Core.Arena;
using IGL.Core.Config;
using IGL.Core.Session;
using IGL.Core.Squad;
using IGL.Game.Bridge;
using IGL.Game.Stage;

namespace IGL.Game.Views;

/// <summary>Three moments of play, shown rather than told (content.md 6).</summary>
public sealed partial class BriefingView : ScreenView
{
    private const double Stagger = 0.25;
    private const float LensTop = 300;
    private const float SayY = 800;

    private static readonly Vector2 LensSize = new(640, 480);

    private readonly TableLens?[] _lenses = new TableLens?[3];
    private readonly List<Node3D> _pieces = new();
    private bool _staged;

    protected override bool Owns(Phase phase) => phase == Phase.Briefing;

    public override void _Process(double delta)
    {
        // Built on the start screen, so the first visitor's briefing does not stall while it is made.
        if (!_staged && View?.Phase == Phase.Attract)
        {
            Stage();
            Show3D(false);
        }

        base._Process(delta);
    }

    protected override void Entered()
    {
        Stage();
        Show3D(true);
    }

    protected override void Left() => Show3D(false);

    private void Show3D(bool on)
    {
        foreach (var piece in _pieces)
        {
            piece.Visible = on;
        }

        foreach (var lens in _lenses)
        {
            lens?.Live(on);
        }
    }

    // Built once, late: the table is raised by the arena view, which may bind after this one.
    private void Stage()
    {
        if (_staged || SkyStage.Current is not { } stage)
        {
            return;
        }

        _staged = true;
        ScreenKit.Defocus(this);
        var shader = GD.Load<Shader>("res://art/shaders/stone.gdshader");

        // Two red pieces on B main, the squad arriving on A, two holding the middle.
        Look(stage, 0, ZoneId.B_MAIN, (Pieces.Enemy(shader), -52), (Pieces.Enemy(shader), 52));
        Look(stage, 1, ZoneId.A_SITE, (Pieces.Teammate(BotId.Nova, shader), -96), (Pieces.Teammate(BotId.Rook, shader), -32),
            (Pieces.Teammate(BotId.Echo, shader), 32), (Pieces.Teammate(BotId.Vale, shader), 96));
        Look(stage, 2, ZoneId.MID, (Pieces.Teammate(BotId.Rook, shader), -48), (Pieces.Teammate(BotId.Vale, shader), 48));
    }

    private void Look(SkyStage stage, int index, ZoneId zone, params (Node3D Piece, float Across)[] pieces)
    {
        var centre = ArenaLayout.ToGodot(stage.Arena.Center(zone));
        foreach (var (piece, across) in pieces)
        {
            var spot = centre + new Vector2(across, 0);
            piece.Position = SkyStage.To3D(spot, stage.Table.HeightAt(spot));
            piece.Scale = Vector3.One * 1.45f;
            AddChild(piece);
            _pieces.Add(piece);
        }

        var lens = new TableLens(SkyStage.To3D(centre, stage.Table.HeightAt(centre) + 0.35f), 9.5f, LensSize);
        _lenses[index] = lens;
        AddChild(lens);
    }

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this, 0.5f);
        const float x = ScreenKit.Margin;
        bool keys = view.KeyboardMode;
        ScreenKit.Over(this, Strings.Get(Strings.UiBriefTitle), x, 150, 176, Palette.CloudWhite, 1400, ScreenKit.Heavy);
        ScreenKit.Over(this, Strings.Get(Strings.UiBriefLine), x, 272, ScreenKit.Label, Palette.Gold, 1400);

        // Spot, then move, then hold: the pieces step down to the right like a sentence being read.
        for (int i = 0; i < 3; i++)
        {
            float t = Motion.At(Shown, 0.1 + (i * Stagger), 0.45);
            if (t > 0)
            {
                Moment(i, t, keys);
            }
        }

        if (keys)
        {
            Glyphs.KeyLine(this, Strings.Get(Strings.UiBriefKeys), x, 996, ScreenKit.Label, Palette.CloudWhite);
        }
        else
        {
            Icons.TalkButton(this, new Vector2(x + 40, 990), 36, Shown);
            ScreenKit.Over(this, Strings.Get(Strings.UiBriefPtt), x + 116, 990, 52, Palette.CloudWhite, 1100);
        }

        double total = 2 * host.Config.PracticeStepSeconds;
        ScreenKit.TimeBar(this, new Rect2(0, ScreenKit.Height - 10, ScreenKit.Width, 10), (view.PhaseTimeLeft ?? total) / total, Palette.Gold);
    }

    private void Moment(int index, float t, bool keys)
    {
        float alpha = Motion.Out(t);
        var at = new Vector2(360 + (index * 600), 0);
        if (_lenses[index] is { } lens)
        {
            lens.Position = new Vector2(at.X - (LensSize.X / 2), LensTop + Motion.Rise(t));
            lens.Modulate = new Color(1, 1, 1, alpha);
        }

        var white = ScreenKit.Fade(Palette.CloudWhite, alpha);
        // All three captions share one baseline, however the islands step.
        float y = SayY;
        string say = Strings.Get(index switch { 0 => Strings.UiBriefEx1, 1 => Strings.UiBriefEx2, _ => Strings.UiBriefEx3 });
        string note = Strings.Get(index switch { 0 => Strings.UiBriefSub1, 1 => Strings.UiBriefSub2, _ => Strings.UiBriefSub3 });
        var quiet = ScreenKit.Fade(Palette.Dim, alpha);
        if (keys)
        {
            // Keyboard mode: the key to press is the big line, with the call it stands for underneath.
            string key = Strings.Get(index switch { 0 => Strings.UiBriefKey1, 1 => Strings.UiBriefKey2, _ => Strings.UiBriefKey3 });
            ScreenKit.Over(this, key, at.X, y, 96, white, 500, ScreenKit.Heavy, HorizontalAlignment.Center);
            ScreenKit.Over(this, say, at.X, y + 72, ScreenKit.Label, ScreenKit.Fade(Palette.Gold, alpha), 500, align: HorizontalAlignment.Center);
            ScreenKit.Over(this, note, at.X, y + 120, ScreenKit.Body, quiet, 500, align: HorizontalAlignment.Center);
        }
        else
        {
            ScreenKit.Over(this, say, at.X, y + 14, 112, white, 500, ScreenKit.Heavy, HorizontalAlignment.Center);
            ScreenKit.Over(this, note, at.X, y + 100, ScreenKit.Body, quiet, 500, align: HorizontalAlignment.Center);
        }
    }
}

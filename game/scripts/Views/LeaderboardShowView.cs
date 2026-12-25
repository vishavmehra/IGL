using System;
using System.Globalization;
using Godot;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Bridge;

namespace IGL.Game.Views;

/// <summary>Today's board right after a session, with the new entry highlighted.</summary>
public sealed partial class LeaderboardShowView : ScreenView, IRankHighlight
{
    private int _rank;
    private int _score;

    protected override bool Owns(Phase phase) => phase == Phase.LeaderboardShow;

    public void ClearHighlight() => _rank = 0;

    public override void OnEvent(GameEvent e)
    {
        if (e is LeaderboardUpdated updated)
        {
            _rank = updated.Rank;
            _score = updated.Score;
        }
        else if (e is ResetCompleted)
        {
            _rank = 0;
        }
    }

    protected override void Paint(IGameHost host, SessionView view)
    {
        ScreenKit.Backdrop(this);
        const float x = ScreenKit.Margin;
        BoardPainter.Heading(this, x, 210);
        if (view.KeyboardMode)
        {
            ScreenKit.Over(this, Strings.Get(Strings.UiBoardKeyboard), x, 640, ScreenKit.Label, Palette.SkyBlue);
        }

        int rows = host.Config.DisplayTopN;
        var top = LeaderboardModel.Top(host.Board, view.KeyboardMode, host.Config);
        float pop = Motion.Reduced ? 1 : Motion.Out(Motion.At(Shown, 0.1, 0.45));
        BoardPainter.Table(this, top, rows, new Rect2(760, 60, 1070, 960), _rank, pop);

        if (_rank > rows)
        {
            // Off the visible table: still tell the player where they landed.
            ScreenKit.Over(this, "#" + _rank.ToString(CultureInfo.InvariantCulture), x, 760, 160, Palette.Gold, font: ScreenKit.Heavy);
            ScreenKit.Over(this, Math.Max(0, _score).ToString("N0", CultureInfo.InvariantCulture), x, 880, 72, Palette.CloudWhite, font: ScreenKit.Heavy);
        }

        BoardPainter.AllTime(this, host.Board.AllTimeBest, x, 1010);
    }
}

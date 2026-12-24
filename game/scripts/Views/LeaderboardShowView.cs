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
        ScreenKit.Text(this, Strings.Get(Strings.UiBoardTitle), 960, 105, 90, Palette.Gold, font: ScreenKit.Heavy);
        if (view.KeyboardMode)
        {
            ScreenKit.Text(this, Strings.Get(Strings.UiBoardKeyboard), 960, 180, 36, Palette.SkyBlue);
        }

        int rows = host.Config.DisplayTopN;
        var top = LeaderboardModel.Top(host.Board, view.KeyboardMode, host.Config);
        float pop = (float)Math.Clamp(Shown / 0.5, 0, 1);
        BoardPainter.Table(this, top, rows, new Rect2(310, 215, 1300, 690), _rank, pop);

        if (_rank > rows)
        {
            // Off the visible table: still tell the player where they landed.
            ScreenKit.Text(this, "#" + _rank.ToString(CultureInfo.InvariantCulture) + "   "
                + Math.Max(0, _score).ToString("N0", CultureInfo.InvariantCulture), 960, 945, 44, Palette.Gold);
        }

        BoardPainter.AllTime(this, host.Board.AllTimeBest, 960, 1015);
    }
}

using System;
using Godot;
using IGL.Core.Config;
using IGL.Core.Leaderboard;
using IGL.Core.Session;
using IGL.Game.Boot;
using IGL.Game.Bridge;
using IGL.Game.Views;

namespace IGL.Game.Board;

/// <summary>
/// The queue-facing board on a second monitor. It stays hidden with one display, where the
/// in-flow leaderboard screen is enough, and never takes keyboard focus from the game.
/// </summary>
public sealed partial class LeaderboardWindow : Window, IGameView, IRankHighlight
{
    private const double ScreenCheckSeconds = 2;

    private BoardCanvas? _canvas;
    private double _sinceCheck;
    private int _screen = -1;
    private int _count;
    private IGameHost? _host;
    private (LeaderboardData? Board, string Day, int Round, bool Keyboard) _drawn;

    /// <summary>Developer preview only: open the window even with a single display.</summary>
    public bool ForceShow { get; set; }

    /// <summary>The monitor staff chose; -1, or one that is not there now, means automatic.</summary>
    public int BoardScreen { get; set; } = -1;

    public LeaderboardWindow()
    {
        // These must be set before the window enters the tree, or it flashes up embedded.
        Visible = false;
        ForceNative = true;
        Unfocusable = true;
        Borderless = true;
        Title = "IGL";
        ContentScaleSize = new Vector2I((int)ScreenKit.Width, (int)ScreenKit.Height);
        ContentScaleMode = ContentScaleModeEnum.CanvasItems;
        ContentScaleAspect = ContentScaleAspectEnum.Keep;
    }

    public override void _Ready()
    {
        _canvas = new BoardCanvas();
        AddChild(_canvas);
    }

    public void Bind(IGameHost host)
    {
        _host = host;
        _canvas!.Host = host;
        Place();
    }

    public void ClearHighlight()
    {
        if (_canvas is not null)
        {
            _canvas.Rank = 0;
            _canvas.QueueRedraw();   // staff just changed the board
        }
    }

    public void OnEvent(GameEvent e)
    {
        if (_canvas is null)
        {
            return;
        }

        if (e is LeaderboardUpdated updated)
        {
            _canvas.Rank = updated.Rank;
            _canvas.SinceUpdate = 0;
            _canvas.QueueRedraw();
        }
        else if (e is PhaseChanged { To: Phase.Calibrate })
        {
            _canvas.Rank = 0;
            _canvas.QueueRedraw();
        }
    }

    public void Refresh(SessionView view)
    {
        if (_canvas is null || _host is null)
        {
            return;
        }

        _canvas.View = view;

        // Only what the table is drawn from. The store hands out a new object after a save and rolls
        // the same one over at midnight; the pop animation redraws itself.
        var board = _host.Board;
        int round = view.Phase is Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve ? view.RoundIndex : -1;
        var now = (board, board.Day, round, view.KeyboardMode);
        if (now != _drawn)
        {
            _drawn = now;
            _canvas.QueueRedraw();
        }
    }

    /// <summary>
    /// Staff hotkey. Two monitors: the game and the board change places. More: the board moves on.
    /// Both choices are remembered.
    /// </summary>
    public void NextScreen()
    {
        int count = DisplayServer.GetScreenCount();
        if (!Visible || count < 2)
        {
            return;
        }

        int main = DisplayServer.WindowGetCurrentScreen();
        var (game, board) = ScreenPlan.Next(main, _screen, count);
        if (game != main)
        {
            DisplayServer.WindowSetCurrentScreen(game);   // VERIFY IN GODOT: with two monitors
            Settings.SaveGameScreen(game);
        }

        MoveTo(board);
        BoardScreen = board;
        Settings.SaveBoardScreen(board);
    }

    public static int Choose(int wanted, int main, int count) => ScreenPlan.Choose(wanted, main, count);

    public override void _Process(double delta)
    {
        // Monitors get plugged in and out during booth setup, and Godot 4.7.2 has no signal for it; a
        // hidden window still processes. A changed count is acted on at once, the rest on a timer.
        _sinceCheck += delta;
        if (_canvas?.Host is not null
            && (_sinceCheck >= ScreenCheckSeconds || DisplayServer.GetScreenCount() != _count))
        {
            _sinceCheck = 0;
            Place();
        }
    }

    private void Place()
    {
        int count = DisplayServer.GetScreenCount();
        _count = count;
        if (count < 2 && !ForceShow)
        {
            Visible = false;
            _screen = -1;
            return;
        }

        if (count < 2)
        {
            Size = new Vector2I(960, 540);
            Position = DisplayServer.ScreenGetPosition(0) + new Vector2I(40, 80);
            _screen = 0;
            Visible = true;
            return;
        }

        // Windows moves windows when monitors come and go, and the game itself can be dragged onto
        // the board's monitor, so both are checked every time rather than trusted.
        int main = DisplayServer.WindowGetCurrentScreen();
        int wanted = BoardScreen >= 0 && BoardScreen < count ? BoardScreen
            : _screen >= 0 && _screen < count ? _screen : main + 1;
        int target = ScreenPlan.Choose(wanted, main, count);
        if (Visible && target == _screen && Position == DisplayServer.ScreenGetPosition(target)
            && Size == DisplayServer.ScreenGetSize(target))
        {
            return;
        }

        Visible = true;
        MoveTo(target);
    }

    // Borderless at the monitor's own rectangle: covers it without exclusive fullscreen's focus grab.
    private void MoveTo(int screen)
    {
        _screen = screen;
        Position = DisplayServer.ScreenGetPosition(screen);
        Size = DisplayServer.ScreenGetSize(screen);
    }

    private sealed partial class BoardCanvas : Control
    {
        public IGameHost? Host;
        public SessionView? View;
        public int Rank;
        public double SinceUpdate = 1;

        public override void _Ready()
        {
            UiFactory.FullRect(this);
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Process(double delta)
        {
            if (SinceUpdate < 1)
            {
                SinceUpdate += delta;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            if (Host is null)
            {
                return;
            }

            ScreenKit.Backdrop(this);
            if (View is { Phase: Phase.RoundIntro or Phase.RoundLive or Phase.RoundResolve } view)
            {
                string now = Strings.Format(Strings.UiBoardNow, ("n", (view.RoundIndex + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                ScreenKit.Surface(this, new Rect2(ScreenKit.Margin - 20, 620, 560, 96), 0.92f, 48);
                DrawCircle(new Vector2(ScreenKit.Margin + 28, 668), 12, Palette.SkyBlue);
                ScreenKit.Text(this, now, ScreenKit.Margin + 60, 668, ScreenKit.Label, Palette.CloudWhite, 450, align: HorizontalAlignment.Left);
            }

            int rows = Host.Config.DisplayTopN;
            float pop = (float)Math.Clamp(SinceUpdate / 0.6, 0, 1);
            var voice = LeaderboardModel.Top(Host.Board, false, Host.Config);
            var keyboard = LeaderboardModel.Top(Host.Board, true, Host.Config);
            bool split = keyboard.Count > 0;
            bool keyboardPlayer = View?.KeyboardMode ?? false;
            // Two tables leave the title less room.
            BoardPainter.Heading(this, ScreenKit.Margin, 180, split ? 470 : 600);
            var area = split ? new Rect2(620, 70, 710, 940) : new Rect2(760, 70, 1070, 940);
            BoardPainter.Table(this, voice, rows, area, keyboardPlayer ? 0 : Rank, pop);
            if (split)
            {
                ScreenKit.Over(this, Strings.Get(Strings.UiBoardKeyboard), 1380, 100, ScreenKit.Label, Palette.SkyBlue, 500);
                BoardPainter.Table(this, keyboard, rows, new Rect2(1380, 150, 480, 860), keyboardPlayer ? Rank : 0, pop);
            }

            BoardPainter.AllTime(this, Host.Board.AllTimeBest, ScreenKit.Margin, 1010);
        }
    }
}

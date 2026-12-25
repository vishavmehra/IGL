namespace IGL.Game.Board;

/// <summary>Which monitor gets the game and which the board. No Godot, so it can be tested.</summary>
public static class ScreenPlan
{
    /// <summary>The wanted monitor, or the one after it when that is the game's own.</summary>
    public static int Choose(int wanted, int game, int count)
    {
        int screen = ((wanted % count) + count) % count;
        return count > 1 && screen == game ? (screen + 1) % count : screen;
    }

    /// <summary>
    /// The staff key's next layout. With two monitors the board has nowhere else to go, so the two
    /// swap; with more, the game stays and the board moves on.
    /// </summary>
    public static (int Game, int Board) Next(int game, int board, int count) => count switch
    {
        < 2 => (game, board),
        2 => (1 - game, game),
        _ => (game, Choose(board + 1, game, count)),
    };
}

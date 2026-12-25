using IGL.Game.Board;

namespace IGL.Voice.Tests;

public class BoothScreenPlanTests
{
    [Theory]
    [InlineData(0, 1, 1, 0)]
    [InlineData(1, 0, 0, 1)]
    public void Two_monitors_swap_game_and_board(int game, int board, int newGame, int newBoard) =>
        Assert.Equal((newGame, newBoard), ScreenPlan.Next(game, board, 2));

    [Fact]
    public void One_monitor_changes_nothing() => Assert.Equal((0, -1), ScreenPlan.Next(0, -1, 1));

    [Fact]
    public void Three_monitors_move_only_the_board_and_skip_the_game()
    {
        Assert.Equal((0, 2), ScreenPlan.Next(0, 1, 3));
        Assert.Equal((0, 1), ScreenPlan.Next(0, 2, 3));
    }

    [Theory]
    [InlineData(0, 0, 2, 1)]
    [InlineData(5, 0, 2, 1)]
    [InlineData(-1, 0, 3, 2)]
    [InlineData(0, 0, 1, 0)]
    public void The_board_never_shares_the_games_monitor_when_there_is_another(int wanted, int game, int count, int expected) =>
        Assert.Equal(expected, ScreenPlan.Choose(wanted, game, count));
}

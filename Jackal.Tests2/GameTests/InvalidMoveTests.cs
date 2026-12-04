using System;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.GameTests;

/// <summary>
/// Ход с номером вне списка доступных ходов не должен менять состояние игры
/// </summary>
public class InvalidMoveTests
{
    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(999)]
    public void InvalidMoveNum_ForcedSubTurn_KeepsForcedMove(int moveNum)
    {
        // Arrange
        var map = new TwoTileMapGenerator(TileParams.Ice(), TileParams.Empty());
        var game = new TestGame(map, 7, piratesPerPlayer: 2);

        /*
        Схема движения пирата:
          P32
           ^
          P31(лёд)
           ^
          P30(корабль)
        */
        var ship = new Position(3, 0);
        var p31 = new Position(3, 1);
        var p32 = new Position(3, 2);

        // высадка с корабля на лёд, дальше пират обязан скользить
        game.Turn(game.GetAvailableMoves().FindIndex(move => move.To.Position == p31));
        var turnNumber = game.TurnNumber;

        // Act
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Turn(moveNum));

        // Assert - ход не пропущен и сабтёрн не сброшен: доступно только скольжение на льду
        Assert.Equal(turnNumber, game.TurnNumber);
        var move = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(p31, move.From.Position);
        Assert.Equal(p32, move.To.Position);

        // обязательный ход по-прежнему выполняется: пират соскальзывает на P32
        game.Turn();
        Assert.Single(game.Board.AllPirates, item => item.Position.Position == p32);
        Assert.Single(game.Board.AllPirates, item => item.Position.Position == ship);
    }

    [Fact]
    public void InvalidMoveNum_OrdinaryTurn_KeepsAvailableMoves()
    {
        // Arrange
        var map = new TwoTileMapGenerator(TileParams.Empty(), TileParams.Empty());
        var game = new TestGame(map, 7, piratesPerPlayer: 2);
        var movesBefore = game.GetAvailableMoves();
        var turnNumber = game.TurnNumber;

        // Act
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Turn(movesBefore.Count));

        // Assert - ход не пропущен, список ходов тот же
        Assert.Equal(turnNumber, game.TurnNumber);
        Assert.Equal(movesBefore, game.GetAvailableMoves());
    }
}

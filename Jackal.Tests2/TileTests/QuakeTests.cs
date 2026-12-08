using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class QuakeTests
{
    [Fact]
    public void SpinnerWithCoinOnUpperLevel_IsNotQuakeTarget()
    {
        // Arrange - разлом, рядом лес с монетой на верхнем уровне
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Quake(),
            [new Position(1, 2)] = TileParams.SpinningForest(),
        }, []);
        var game = new TestGame(map);

        // высадка с корабля, возвращаем пирата на корабль, добавляем Пятницу
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(3, 2));
        game.AddCoin(new TilePosition(1, 2, 1));

        // Act - Пятница открывает разлом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - лес с монетой не подходит для обмена
        Assert.DoesNotContain(game.GetAvailableMoves(), m => m.WithQuakeFirst && m.To.Position == new Position(1, 2));

        // Act - Пятница меняет местами открытую клетку и закрытую
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(3, 2), friday);
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(2, 3), friday);

        // Assert - клетки поменялись местами, монета осталась на лесу
        Assert.Equal(TileType.Unknown, game.Board.Map[3, 2].Type);
        Assert.Equal(TileType.Empty, game.Board.Map[2, 3].Type);
        Assert.Equal(TileType.Spinning, game.Board.Map[1, 2].Type);
        Assert.Equal(1, game.Board.Map[1, 2].Levels[1].Coins);
    }

    [Fact]
    public void SpinnerWithoutCoin_IsQuakeTarget()
    {
        // Arrange - разлом, рядом открытый лес без монет
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Quake(),
            [new Position(1, 2)] = TileParams.SpinningForest(),
        }, []);
        var game = new TestGame(map);

        // высадка с корабля, возвращаем пирата на корабль, добавляем Пятницу
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(3, 2));

        // Act - Пятница открывает разлом и меняет местами лес и открытую клетку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(1, 2, 1), friday);
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(3, 2), friday);

        // Assert - клетки поменялись местами
        Assert.Equal(TileType.Empty, game.Board.Map[1, 2].Type);
        Assert.Equal(TileType.Spinning, game.Board.Map[3, 2].Type);
        Assert.Equal(2, game.Board.Map[3, 2].Levels.Count);
    }
}

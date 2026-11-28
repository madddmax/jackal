using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class IceTests
{
    [Fact]
    public void OneIce_MovingToWater()
    {
        // Arrange
        var map = new TwoTileMapGenerator(TileParams.Ice(), TileParams.Empty());
        var game = new TestGame(map, 7);

        Assert.Single(game.Board.AllPirates);

        /*
        Схема движения пирата:
          P22     <    P32
           v            ^  
        P21(лёд)     P31(лёд)
           v            ^   
        P20(вода) > P30(корабль)
        */

        var p30 = new Position(3, 0);
        var p31 = new Position(3, 1);
        var p32 = new Position(3, 2);
        var p20 = new Position(2, 0);
        var p21 = new Position(2, 1);
        var p22 = new Position(2, 2);

        List<int> GetMovesIndexesToPosition(Position position)
        {
            var moves = game.GetAvailableMoves();
            var movesIndexes = moves.Select((move, index) => new { move, index })
                .Where(x => x.move.To.Position == position)
                .Select(x => x.index)
                .ToList();
            return movesIndexes;
        }

        int GetMoveIndexToPosition(Position position)
        {
            var indexes = GetMovesIndexesToPosition(position);
            Assert.NotEmpty(indexes);
            return indexes.First();
        }

        void AssertPiratePosition(Position position)
        {
            Assert.Equal(new TilePosition(position), game.Board.AllPirates[0].Position);
        }

        // Высадка с корабля на лёд
        game.Turn(GetMoveIndexToPosition(p31));
        AssertPiratePosition(p31);

        // Скольжение на льду вверх
        game.Turn();
        AssertPiratePosition(p32);

        // Ход влево
        game.Turn(GetMoveIndexToPosition(p22));
        AssertPiratePosition(p22);

        // Ход вниз, на лед
        game.Turn(GetMoveIndexToPosition(p21));
        AssertPiratePosition(p21);

        // Скольжение на льду вниз, в воду
        game.Turn();
        AssertPiratePosition(p20);

        // Ход вправо, на корабль
        game.Turn(GetMoveIndexToPosition(p30));
        AssertPiratePosition(p30);

        // Высадка с корабля, через лёд
        game.Turn(GetMoveIndexToPosition(p32));
        AssertPiratePosition(p32);

        // Ход влево
        game.Turn(GetMoveIndexToPosition(p22));
        AssertPiratePosition(p22);

        // Теперь хода в воду не должно быть в списке доступных
        var movesIndexes = GetMovesIndexesToPosition(p20);
        Assert.Empty(movesIndexes);
    }

    [Fact]
    public void OpenIceThenArrow_GetAvailableMoves_ReturnMoveToWater()
    {
        // Arrange
        /*
        Схема движения пирата:
          P32 > P22(лёд) > P12(стрелка) > P02(вода)
        */

        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            { new Position(2, 2), TileParams.Ice() },
            { new Position(1, 2), TileParams.FourArrowsPerpendicular() }
        });
        var game = new TestGame(map);

        // лёд и стрелка уже открыты
        game.Board.OpenTile(new Position(3, 2));
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(1, 2));

        game.AddOwnTeamPirate(new TilePosition(3, 2), PirateType.Usual);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert
        // составной ход, где сначала лёд, а последняя стрелка - в воду прыгать можно
        Assert.Contains(moves, m =>
            m.From.Position == new Position(3, 2) &&
            m.To.Position == new Position(0, 2));
    }

    /// <summary>
    /// Генератор карты с заданными клетками, остальные клетки земли пустые
    /// </summary>
    private class FixedMapGenerator(Dictionary<Position, TileParams> tiles) : IMapGenerator
    {
        public int MapId => 1;

        public string TilesPackName => "unit-test";

        public int TotalCoins => 1;

        public Tile GetNext(Position position)
        {
            var tileParams = tiles.TryGetValue(position, out var knownTile) ? knownTile.Clone() : TileParams.Empty();
            tileParams.Position = position;

            var tile = new Tile(tileParams);
            tile.Levels[0].Coins = tile.CoinsCount();
            tile.Levels[0].BigCoins = tile.BigCoinsCount();

            return tile;
        }

        public void Swap(Position from, Position to)
        {
            var fromTile = tiles.GetValueOrDefault(from);
            var toTile = tiles.GetValueOrDefault(to);

            if (toTile != null)
                tiles[from] = toTile;
            else
                tiles.Remove(from);

            if (fromTile != null)
                tiles[to] = fromTile;
            else
                tiles.Remove(to);
        }

        public bool HasUnassignedTiles => false;

        public Tile TakeNextUnassignedTile(Position position) =>
            throw new System.NotSupportedException("No unassigned tiles");
    }
}
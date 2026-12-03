using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2;

public class TestMapGeneratorTests
{
    [Fact]
    public void SetTile_SameTypeOnRandomMap_SwapsTilesAndCountsCoins()
    {
        // Arrange - случайная карта 7x7, в немонетной клетке ставим 5 монет
        const int mapId = 1;
        const int mapSize = 7;
        var randomMap = new RandomMapGenerator(mapId, mapSize);
        var target = GetAllLandPositions(mapSize).First(p => randomMap.GetNext(p).Type != TileType.Coin);

        // Act
        var map = new TestMapGenerator(mapId, mapSize).SetTile(target, TileParams.Coin(5));

        // Assert - в заданной клетке 5 монет, она поменялась местами с монетой случайной карты,
        // остальные клетки не тронуты
        var tile = map.GetNext(target);
        Assert.Equal(TileType.Coin, tile.Type);
        Assert.Equal(5, tile.Code);
        Assert.Equal(5, tile.Coins);

        var changed = GetAllLandPositions(mapSize)
            .Where(p => randomMap.GetNext(p).Equals(map.GetNext(p)) == false)
            .ToList();
        Assert.Equal(2, changed.Count);
        var source = changed.Single(p => p != target);
        Assert.Equal(TileType.Coin, randomMap.GetNext(source).Type);
        AssertSameTiles(randomMap.GetNext(target), map.GetNext(source));
        Assert.Equal(randomMap.TotalCoins + 5 - randomMap.GetNext(source).Code, map.TotalCoins);
    }

    [Fact]
    public void SetTile_FridayLeftInDeck_FridayIsSingleAndFoundAtLanding()
    {
        // Arrange - карта 7x7, где Пятница остался в колоде, ставим его в место высадки
        const int mapSize = 7;
        var mapId = Enumerable.Range(1, 50)
            .First(id => GetAllLandTiles(id, mapSize).Any(t => t.Type == TileType.Friday) == false);
        var landing = new Position((mapSize - 1) / 2, 1);
        var randomMap = new RandomMapGenerator(mapId, mapSize);
        var landingTile = randomMap.GetNext(landing);

        var map = new TestMapGenerator(mapId, mapSize).SetTile(landing, TileParams.Friday());

        // Assert - на карте один Пятница, остальные клетки не тронуты,
        // монеты закрытой Пятницей случайной клетки больше не добыть
        Assert.Equal(TileType.Friday, map.GetNext(landing).Type);
        Assert.Single(GetAllLandPositions(mapSize), p => map.GetNext(p).Type == TileType.Friday);
        Assert.All(GetAllLandPositions(mapSize).Where(p => p != landing),
            p => Assert.Equal(randomMap.GetNext(p), map.GetNext(p)));
        Assert.Equal(
            randomMap.TotalCoins - landingTile.Coins - landingTile.BigCoins * Constants.BigCoinValue,
            map.TotalCoins);

        // Act - игра создаётся, высадка открывает Пятницу
        var game = new TestGame(map, mapSize);
        game.SetMoveAndTurn(landing.X, landing.Y);

        // Assert
        Assert.Single(game.Board.AllPirates, p => p.Type == PirateType.Friday);
    }

    [Fact]
    public void SetTile_FridayOnRandomMap_FridayMovesToPositionStaysSingle()
    {
        // Arrange - карта 13x13, где Пятница уже на карте, ставим его в место высадки
        const int mapSize = 13;
        var mapId = Enumerable.Range(1, 50)
            .First(id => GetAllLandTiles(id, mapSize).Any(t => t.Type == TileType.Friday));
        var landing = new Position((mapSize - 1) / 2, 1);
        var randomMap = new RandomMapGenerator(mapId, mapSize);
        var fridayPosition = GetAllLandPositions(mapSize)
            .Single(p => randomMap.GetNext(p).Type == TileType.Friday);

        var map = new TestMapGenerator(mapId, mapSize).SetTile(landing, TileParams.Friday());

        // Assert - Пятница переехал в место высадки и остался один,
        // прежняя клетка высадки встала на его место, число монет не изменилось
        Assert.Equal(TileType.Friday, map.GetNext(landing).Type);
        Assert.Single(GetAllLandPositions(mapSize), p => map.GetNext(p).Type == TileType.Friday);
        Assert.Equal(randomMap.GetNext(landing).Type, map.GetNext(fridayPosition).Type);
        Assert.Equal(randomMap.TotalCoins, map.TotalCoins);

        // Act - игра создаётся, высадка открывает Пятницу
        var game = new TestGame(map, mapSize);
        game.SetMoveAndTurn(landing.X, landing.Y);

        // Assert
        Assert.Single(game.Board.AllPirates, p => p.Type == PirateType.Friday);
    }

    [Fact]
    public void Swap_AfterSetTile_SetTileMovesToNewPosition()
    {
        // Arrange
        const int mapId = 1;
        const int mapSize = 7;
        var setted = new Position(3, 1);
        var other = new Position(3, 3);
        var randomMap = new RandomMapGenerator(mapId, mapSize);
        var map = new TestMapGenerator(mapId, mapSize).SetTile(setted, TileParams.RumBottle(2));

        // Act - обмен клеток разломом
        map.Swap(setted, other);

        // Assert - заданная клетка переехала на новое место,
        // на её месте клетка из другой позиции
        Assert.Equal(TileType.RumBottle, map.GetNext(other).Type);
        Assert.Equal(2, map.GetNext(other).Code);
        AssertSameTiles(randomMap.GetNext(other), map.GetNext(setted));

        // Act - обратный обмен
        map.Swap(setted, other);

        // Assert - заданная клетка вернулась на своё место,
        // в другой позиции снова случайная клетка
        Assert.Equal(TileType.RumBottle, map.GetNext(setted).Type);
        Assert.Equal(2, map.GetNext(setted).Code);
        AssertSameTiles(randomMap.GetNext(other), map.GetNext(other));
    }

    [Fact]
    public void TakeNextUnassignedTile_AfterSetTile_ReplacesSetTileWithDeckTile()
    {
        // Arrange
        const int mapId = 1;
        const int mapSize = 7;
        var setted = new Position(3, 1);
        var randomMap = new RandomMapGenerator(mapId, mapSize);
        var map = new TestMapGenerator(mapId, mapSize).SetTile(setted, TileParams.RumBottle(2));
        Assert.True(map.HasUnassignedTiles);
        var coinsBefore = map.TotalCoins;
        var randomCoinsBefore = randomMap.TotalCoins;

        // Act - покупка клетки в позиции явной клетки
        var tile = map.TakeNextUnassignedTile(setted);

        // Assert - в позиции клетка из колоды, как на случайной карте,
        // число монет выросло на столько же
        var randomTile = randomMap.TakeNextUnassignedTile(setted);
        Assert.Equal(randomTile.Type, tile.Type);
        Assert.Equal(randomTile.Code, tile.Code);
        AssertSameTiles(randomTile, map.GetNext(setted));
        Assert.Equal(randomMap.TotalCoins - randomCoinsBefore, map.TotalCoins - coinsBefore);
        Assert.Equal(randomMap.HasUnassignedTiles, map.HasUnassignedTiles);
    }

    /// <summary>
    /// Клетки равны по типу, коду и направлению, позиции могут отличаться
    /// </summary>
    private static void AssertSameTiles(Tile expected, Tile actual)
    {
        Assert.Equal(expected.Type, actual.Type);
        Assert.Equal(expected.Code, actual.Code);
        Assert.Equal(expected.Direction, actual.Direction);
    }

    /// <summary>
    /// Все клетки суши карты
    /// </summary>
    private static IEnumerable<Position> GetAllLandPositions(int mapSize)
    {
        for (var x = 1; x <= mapSize - 2; x++)
        {
            for (var y = 1; y <= mapSize - 2; y++)
            {
                var position = new Position(x, y);
                if (Utils.InCorners(position, 1, mapSize - 2) == false)
                    yield return position;
            }
        }
    }

    /// <summary>
    /// Все клетки суши случайной карты
    /// </summary>
    private static IEnumerable<Tile> GetAllLandTiles(int mapId, int mapSize) =>
        GetAllLandPositions(mapSize).Select(new RandomMapGenerator(mapId, mapSize).GetNext);
}

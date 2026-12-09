using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Xunit;

namespace Jackal.Tests2;

public class RandomMapGeneratorTests
{
    [Fact]
    public void PullOut_PackSizeEqualsLandTiles_WholePackIsOnMap()
    {
        // регрессия: последняя клетка набора не раздавалась на карту,
        // а одна случайная клетка попадала на карту дважды
        const int mapSize = 13;
        string[] tilesPackNames = [TilesPackFactory.AllGold, TilesPackFactory.Basic, TilesPackFactory.TreasuryIsland];

        foreach (var tilesPackName in tilesPackNames)
        {
            var pack = TilesPackFactory.Create(tilesPackName).AllTiles;

            for (var mapId = 1; mapId <= 50; mapId++)
            {
                var map = new RandomMapGenerator(mapId, mapSize, tilesPackName);
                var mapTiles = GetAllLandPositions(mapSize).Select(map.GetNext).ToList();

                // весь набор на карте: по каждому типу клеток столько же, сколько в наборе
                foreach (var type in pack.Select(t => t.Type).Distinct())
                {
                    var packCount = pack.Count(t => t.Type == type);
                    var mapCount = mapTiles.Count(t => t.Type == type);
                    Assert.True(packCount == mapCount, $"{tilesPackName}, mapId={mapId}: {type} в наборе {packCount}, на карте {mapCount}");
                }

                // колода пуста, число монет равно золоту набора
                Assert.False(map.HasUnassignedTiles);
                var packGold = pack.Sum(t => t.Type == TileType.Coin ? t.Code :
                    t.Type == TileType.BigCoin ? t.Code * Constants.BigCoinValue : 0);
                Assert.Equal(packGold, map.TotalCoins);
            }
        }
    }

    [Fact]
    public void PullOut_LastPackTileCanBeDealt()
    {
        // регрессия: последняя клетка набора никогда не раздавалась на карту
        // и всегда оставалась в колоде; в наборе fast это десятый разлом
        const int mapSize = 13;
        var pack = TilesPackFactory.Create(TilesPackFactory.Fast).AllTiles;
        var quakesInPack = pack.Count(t => t.Type == TileType.Quake);

        var anyMapWithAllQuakes = Enumerable.Range(1, 50).Any(mapId =>
            GetAllLandPositions(mapSize)
                .Select(new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Fast).GetNext)
                .Count(t => t.Type == TileType.Quake) == quakesInPack);

        Assert.True(anyMapWithAllQuakes);
    }

    [Fact]
    public void PullOut_AnyPack_DeckIsPackRemainder()
    {
        // регрессия: дубль клетки оставляет в колоде лишнюю клетку
        string[] tilesPackNames =
        [
            TilesPackFactory.Extended, TilesPackFactory.Basic, TilesPackFactory.BasicExpansion,
            TilesPackFactory.TreasuryIsland, TilesPackFactory.Fast, TilesPackFactory.Imbalance,
            TilesPackFactory.AllGold, TilesPackFactory.Testing
        ];
        int[] mapSizes = [7, 9, 11, 13];

        foreach (var tilesPackName in tilesPackNames)
        {
            var packSize = TilesPackFactory.Create(tilesPackName).AllTiles.Length;

            foreach (var mapSize in mapSizes)
            {
                var landTilesCount = GetAllLandPositions(mapSize).Count();

                for (var mapId = 1; mapId <= 20; mapId++)
                {
                    var map = new RandomMapGenerator(mapId, mapSize, tilesPackName);

                    // в колоде ровно остаток набора после раздачи на карту
                    var landing = new Position((mapSize - 1) / 2, 1);
                    Assert.Equal(packSize - landTilesCount, TakeAllUnassignedTiles(map, landing).Count);
                }
            }
        }
    }

    [Fact]
    public void PullOut_PackSmallerThanLandTiles_Throws()
    {
        // клетки набора не покрывают сушу карты 15x15
        Assert.Throws<Exception>(() => new RandomMapGenerator(1, 15, TilesPackFactory.Basic));
    }

    [Fact]
    public void TakeNextUnassignedTile_DeckIsShuffled_FirstTileIsNotAlwaysTheSame()
    {
        // регрессия: колода не тасовалась, и покупка клетки за монету на 7x7
        // всегда давала первую оставшуюся клетку набора - сундук с 1 монетой
        const int mapSize = 7;
        var firstDeckTiles = Enumerable.Range(1, 50)
            .Select(mapId => new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Basic)
                .TakeNextUnassignedTile(new Position(2, 1)))
            .Select(t => (t.Type, t.Code))
            .ToList();

        // первая клетка колоды на разных картах разная
        var distinctTiles = firstDeckTiles.Distinct().ToList();
        Assert.True(distinctTiles.Count > 1, $"первая клетка колоды на всех картах: {string.Join(", ", distinctTiles)}");
    }

    [Fact]
    public void TakeNextUnassignedTile_DeckIsShuffled_CompositionIsPackRemainder()
    {
        // тасовка меняет только порядок колоды, состав - по-прежнему остаток набора;
        // наборы без дыр: одиночная дыра при раздаче заменяется пустой клеткой
        string[] tilesPackNames = [TilesPackFactory.Basic, TilesPackFactory.AllGold];
        int[] mapSizes = [7, 9, 11];

        foreach (var tilesPackName in tilesPackNames)
        {
            var pack = TilesPackFactory.Create(tilesPackName).AllTiles;

            foreach (var mapSize in mapSizes)
            {
                for (var mapId = 1; mapId <= 20; mapId++)
                {
                    var map = new RandomMapGenerator(mapId, mapSize, tilesPackName);
                    var mapTiles = GetAllLandPositions(mapSize).Select(map.GetNext).ToList();
                    var landing = new Position((mapSize - 1) / 2, 1);
                    var deckTiles = TakeAllUnassignedTiles(map, landing);

                    foreach (var type in pack.Select(t => t.Type).Distinct())
                    {
                        var packCount = pack.Count(t => t.Type == type);
                        var count = mapTiles.Count(t => t.Type == type) + deckTiles.Count(t => t.Type == type);
                        Assert.True(packCount == count, $"{tilesPackName}, {mapSize}x{mapSize}, mapId={mapId}: {type} в наборе {packCount}, на карте и в колоде {count}");
                    }
                }
            }
        }
    }

    /// <summary>
    /// Все нераспределенные клетки колоды генератора в порядке выдачи,
    /// колода разбирается покупкой клеток в указанную позицию
    /// </summary>
    private static List<Tile> TakeAllUnassignedTiles(RandomMapGenerator map, Position position)
    {
        var tiles = new List<Tile>();
        while (map.HasUnassignedTiles)
        {
            tiles.Add(map.TakeNextUnassignedTile(position));
        }

        return tiles;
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
                {
                    yield return position;
                }
            }
        }
    }
}

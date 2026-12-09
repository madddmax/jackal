using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class TestingTilesPackTests
{
    [Fact]
    public void TestingTilesPack_SameTilesAsExtendedPack()
    {
        var pack = new TestingTilesPack();

        Assert.Equal(120, pack.AllTiles.Length);
        Assert.Equal(10, pack.AllTiles.Count(t => t.Type == TileType.Empty));
        Assert.Equal(1, pack.AllTiles.Count(t => t.Type == TileType.Friday));
        Assert.Equal(1, pack.AllTiles.Count(t => t.Type == TileType.Missioner));
    }

    [Fact]
    public void RandomMap_TestingTilesPack_FixedTilesAtLanding()
    {
        const int mapSize = 13;
        var mid = (mapSize - 1) / 2;

        for (var mapId = 1; mapId <= 10; mapId++)
        {
            var map = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Testing);

            // 1-я команда (нижний берег): Пятница на высадке, рядом бутылка и бочка рома,
            // самолет на клетку ближе к центру от высадки
            Assert.Equal(TileType.Friday, map.GetNext(new Position(mid, 1)).Type);
            Assert.Equal(TileType.RumBottle, map.GetNext(new Position(mid - 1, 1)).Type);
            Assert.Equal(TileType.RumBarrel, map.GetNext(new Position(mid + 1, 1)).Type);
            Assert.Equal(TileType.Airplane, map.GetNext(new Position(mid, 2)).Type);

            // 2-я команда (левый берег): маяк на высадке, рядом по берегу две дыры
            Assert.Equal(TileType.Lighthouse, map.GetNext(new Position(1, mid)).Type);
            Assert.Equal(TileType.Hole, map.GetNext(new Position(1, mid - 1)).Type);
            Assert.Equal(TileType.Hole, map.GetNext(new Position(1, mid + 1)).Type);

            // 3-я команда (верхний берег): миссионер на высадке, рядом бутылка и бочка рома
            Assert.Equal(TileType.Missioner, map.GetNext(new Position(mid, mapSize - 2)).Type);
            Assert.Equal(TileType.RumBottle, map.GetNext(new Position(mid - 1, mapSize - 2)).Type);
            Assert.Equal(TileType.RumBarrel, map.GetNext(new Position(mid + 1, mapSize - 2)).Type);

            // 4-я команда (правый берег): трава на высадке, рядом по берегу лед и стрелка
            Assert.Equal(TileType.Cannabis, map.GetNext(new Position(mapSize - 2, mid)).Type);
            Assert.Equal(TileType.Ice, map.GetNext(new Position(mapSize - 2, mid - 1)).Type);
            Assert.Equal(TileType.Arrow, map.GetNext(new Position(mapSize - 2, mid + 1)).Type);
        }
    }

    [Fact]
    public void RandomMap_TestingTilesPack_DoesNotChangeTilesOnMap()
    {
        const int mapSize = 13;
        var extendedMap = new RandomMapGenerator(1, mapSize, TilesPackFactory.Extended);
        var testingMap = new RandomMapGenerator(1, mapSize, TilesPackFactory.Testing);

        var extendedTiles = GetAllLandPositions(mapSize)
            .Select(extendedMap.GetNext)
            .Select(t => t.Type)
            .OrderBy(t => t)
            .ToList();

        var testingTiles = GetAllLandPositions(mapSize)
            .Select(testingMap.GetNext)
            .Select(t => t.Type)
            .OrderBy(t => t)
            .ToList();

        // раскладка тестового набора - только перестановка клеток extended
        Assert.Equal(extendedTiles, testingTiles);
        Assert.Equal(extendedMap.TotalCoins, testingMap.TotalCoins);
    }

    [Fact]
    public void RandomMap_TestingTilesPack_FixedTilesAtLanding_OnAnyMapSize()
    {
        // на картах меньшего размера клетки раскладки могут остаться в колоде
        int[] mapSizes = [7, 9, 11, 13];

        foreach (var mapSize in mapSizes)
        {
            var mid = (mapSize - 1) / 2;

            for (var mapId = 1; mapId <= 50; mapId++)
            {
                var map = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Testing);

                // 1-я команда (нижний берег): Пятница на высадке, рядом бутылка и бочка рома
                Assert.Equal(TileType.Friday, map.GetNext(new Position(mid, 1)).Type);
                Assert.Equal(TileType.RumBottle, map.GetNext(new Position(mid - 1, 1)).Type);
                Assert.Equal(TileType.RumBarrel, map.GetNext(new Position(mid + 1, 1)).Type);

                // 2-я команда (левый берег): маяк на высадке, рядом по берегу две дыры
                Assert.Equal(TileType.Lighthouse, map.GetNext(new Position(1, mid)).Type);
                Assert.Equal(TileType.Hole, map.GetNext(new Position(1, mid - 1)).Type);
                Assert.Equal(TileType.Hole, map.GetNext(new Position(1, mid + 1)).Type);

                // 3-я команда (верхний берег): миссионер на высадке, рядом бутылка и бочка рома
                Assert.Equal(TileType.Missioner, map.GetNext(new Position(mid, mapSize - 2)).Type);
                Assert.Equal(TileType.RumBottle, map.GetNext(new Position(mid - 1, mapSize - 2)).Type);
                Assert.Equal(TileType.RumBarrel, map.GetNext(new Position(mid + 1, mapSize - 2)).Type);

                // 4-я команда (правый берег): трава на высадке, рядом по берегу лед и стрелка
                Assert.Equal(TileType.Cannabis, map.GetNext(new Position(mapSize - 2, mid)).Type);
                Assert.Equal(TileType.Ice, map.GetNext(new Position(mapSize - 2, mid - 1)).Type);
                Assert.Equal(TileType.Arrow, map.GetNext(new Position(mapSize - 2, mid + 1)).Type);
            }
        }
    }

    [Fact]
    public void RandomMap_TestingTilesPack_LayoutTilesLeftInDeck()
    {
        // регрессия: миссионер для раскладки остался в колоде нераспределенных клеток
        const int mapSize = 11;
        var mid = (mapSize - 1) / 2;

        // карта, где миссионер не среди выбранных на карту клеток набора
        var mapId = Enumerable.Range(1, 50)
            .First(id => GetAllLandTiles(id, mapSize).Any(t => t.Type == TileType.Missioner) == false);

        var extendedMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Extended);
        var testingMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Testing);

        // обмен клеток раскладки с колодой не меняет число монет на карте
        Assert.Equal(extendedMap.TotalCoins, testingMap.TotalCoins);

        // 1-я команда (нижний берег): Пятница на высадке, рядом бутылка и бочка рома,
        // самолет на клетку ближе к центру от высадки
        Assert.Equal(TileType.Friday, testingMap.GetNext(new Position(mid, 1)).Type);
        Assert.Equal(TileType.RumBottle, testingMap.GetNext(new Position(mid - 1, 1)).Type);
        Assert.Equal(TileType.RumBarrel, testingMap.GetNext(new Position(mid + 1, 1)).Type);
        Assert.Equal(TileType.Airplane, testingMap.GetNext(new Position(mid, 2)).Type);

        // 2-я команда (левый берег): маяк на высадке, рядом по берегу две дыры
        Assert.Equal(TileType.Lighthouse, testingMap.GetNext(new Position(1, mid)).Type);
        Assert.Equal(TileType.Hole, testingMap.GetNext(new Position(1, mid - 1)).Type);
        Assert.Equal(TileType.Hole, testingMap.GetNext(new Position(1, mid + 1)).Type);

        // 3-я команда (верхний берег): миссионер на высадке, рядом бутылка и бочка рома
        Assert.Equal(TileType.Missioner, testingMap.GetNext(new Position(mid, mapSize - 2)).Type);
        Assert.Equal(TileType.RumBottle, testingMap.GetNext(new Position(mid - 1, mapSize - 2)).Type);
        Assert.Equal(TileType.RumBarrel, testingMap.GetNext(new Position(mid + 1, mapSize - 2)).Type);

        // 4-я команда (правый берег): трава на высадке, рядом по берегу лед и стрелка
        Assert.Equal(TileType.Cannabis, testingMap.GetNext(new Position(mapSize - 2, mid)).Type);
        Assert.Equal(TileType.Ice, testingMap.GetNext(new Position(mapSize - 2, mid - 1)).Type);
        Assert.Equal(TileType.Arrow, testingMap.GetNext(new Position(mapSize - 2, mid + 1)).Type);
    }

    [Fact]
    public void RandomMap_TestingTilesPack_NotEnoughTilesForExchange_OnSmallMap()
    {
        // регрессия: на карте 7x7 клеткам раскладки не хватило клеток вне раскладки для обмена с колодой
        const int mapId = 34;
        const int mapSize = 7;
        var mid = (mapSize - 1) / 2;

        var extendedMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Extended);
        var testingMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Testing);

        // обмен клеток раскладки с колодой не меняет число монет на карте
        Assert.Equal(extendedMap.TotalCoins, testingMap.TotalCoins);

        // 1-я команда: Пятница на высадке, рядом бутылка и бочка рома,
        // самолет на клетку ближе к центру от высадки
        Assert.Equal(TileType.Friday, testingMap.GetNext(new Position(mid, 1)).Type);
        Assert.Equal(TileType.RumBottle, testingMap.GetNext(new Position(mid - 1, 1)).Type);
        Assert.Equal(TileType.RumBarrel, testingMap.GetNext(new Position(mid + 1, 1)).Type);
        Assert.Equal(TileType.Airplane, testingMap.GetNext(new Position(mid, 2)).Type);

        // 2-я команда: маяк на высадке, рядом по берегу две дыры
        Assert.Equal(TileType.Lighthouse, testingMap.GetNext(new Position(1, mid)).Type);
        Assert.Equal(TileType.Hole, testingMap.GetNext(new Position(1, mid - 1)).Type);
        Assert.Equal(TileType.Hole, testingMap.GetNext(new Position(1, mid + 1)).Type);

        // 3-я команда: миссионер на высадке, рядом бутылка и бочка рома
        Assert.Equal(TileType.Missioner, testingMap.GetNext(new Position(mid, mapSize - 2)).Type);
        Assert.Equal(TileType.RumBottle, testingMap.GetNext(new Position(mid - 1, mapSize - 2)).Type);
        Assert.Equal(TileType.RumBarrel, testingMap.GetNext(new Position(mid + 1, mapSize - 2)).Type);

        // 4-я команда: трава на высадке, рядом по берегу лед и стрелка
        Assert.Equal(TileType.Cannabis, testingMap.GetNext(new Position(mapSize - 2, mid)).Type);
        Assert.Equal(TileType.Ice, testingMap.GetNext(new Position(mapSize - 2, mid - 1)).Type);
        Assert.Equal(TileType.Arrow, testingMap.GetNext(new Position(mapSize - 2, mid + 1)).Type);
    }

    /// <summary>
    /// Все клетки суши случайной карты набора extended
    /// </summary>
    private static IEnumerable<Tile> GetAllLandTiles(int mapId, int mapSize) =>
        GetAllLandPositions(mapSize).Select(new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Extended).GetNext);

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

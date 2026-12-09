using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class AllGoldTilesPackTests
{
    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(11)]
    [InlineData(13)]
    public void RandomMap_AllGoldTilesPack_TotalCoinsEqualsGoldOnMap(int mapSize)
    {
        // регрессия: первая клетка набора - большая монета (3 монеты), а не сундук с 1 монетой,
        // поэтому TotalCoins оказывался на 2 меньше золота на карте
        for (var mapId = 1; mapId <= 50; mapId++)
        {
            var map = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.AllGold);

            var goldOnMap = GetAllLandPositions(mapSize)
                .Select(map.GetNext)
                .Sum(t => t.Coins + t.BigCoins * Constants.BigCoinValue);

            Assert.Equal(goldOnMap, map.TotalCoins);
        }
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

using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;

namespace Jackal.Tests2;

/// <summary>
/// Генератор тестовой карты: случайная карта RandomMapGenerator,
/// в которой отдельные клетки явно заданы через SetTile
/// </summary>
public class TestMapGenerator(int mapId, int mapSize, string? tilesPackName = null) : IMapGenerator
{
    private readonly RandomMapGenerator _randomMap = new(mapId, mapSize, tilesPackName);

    /// <summary>
    /// Явно заданные клетки по позициям
    /// </summary>
    private readonly Dictionary<Position, TileParams> _tiles = [];

    /// <summary>
    /// Поправка к числу монет случайной карты
    /// за явно заданные клетки, замененные клетками из колоды
    /// </summary>
    private int _replacedCoinsDelta;

    public int MapId => _randomMap.MapId;

    public string TilesPackName => _randomMap.TilesPackName;

    /// <summary>
    /// Всего золота на карте: монеты случайной карты с поправкой на явные клетки -
    /// для каждой такой клетки её монеты вместо монет скрытой под ней случайной клетки
    /// </summary>
    public int TotalCoins => _randomMap.TotalCoins + _replacedCoinsDelta +
                             _tiles.Sum(pair => CoinsCount(pair.Value) - CoinsCount(_randomMap.GetNext(pair.Key)));

    /// <summary>
    /// Явно задать клетку в позиции, вызывается при подготовке карты до начала игры.
    /// Если на случайной карте уже есть клетка этого типа, она меняется местами
    /// с клеткой в заданной позиции, поэтому состав клеток на карте не меняется;
    /// если такой клетки на карте нет, заданная клетка закрывает собой случайную.
    /// Клетка в заданной позиции получает параметры tileParams (код, направление)
    /// </summary>
    /// <param name="position">Позиция клетки</param>
    /// <param name="tileParams">Параметры клетки</param>
    public TestMapGenerator SetTile(Position position, TileParams tileParams)
    {
        if (_randomMap.GetNext(position).Type != tileParams.Type)
        {
            // ищем такую же клетку вне уже заданных позиций
            var source = GetAllLandPositions()
                .FirstOrDefault(pos => _tiles.ContainsKey(pos) == false && _randomMap.GetNext(pos).Type == tileParams.Type);
            if (source != null)
            {
                _randomMap.Swap(source, position);
            }
        }

        _tiles[position] = tileParams.Clone();

        return this;
    }

    public Tile GetNext(Position position)
    {
        if (_tiles.TryGetValue(position, out var tileParams) == false)
            return _randomMap.GetNext(position);

        return CreateTile(tileParams, position);
    }

    public void Swap(Position from, Position to)
    {
        _randomMap.Swap(from, to);

        // явно заданные клетки переезжают вместе с обменом
        _tiles.TryGetValue(from, out var fromTileParams);
        _tiles.TryGetValue(to, out var toTileParams);

        if (toTileParams != null)
            _tiles[from] = toTileParams;
        else
            _tiles.Remove(from);

        if (fromTileParams != null)
            _tiles[to] = fromTileParams;
        else
            _tiles.Remove(to);
    }

    public bool HasUnassignedTiles => _randomMap.HasUnassignedTiles;

    public Tile TakeNextUnassignedTile(Position position)
    {
        // купленная клетка заменяет явную клетку вместе со скрытой под ней случайной,
        // поправка монет для них сохраняется, как для любой замененной клетки
        if (_tiles.Remove(position, out var tileParams))
        {
            _replacedCoinsDelta += CoinsCount(tileParams) - CoinsCount(_randomMap.GetNext(position));
        }

        return _randomMap.TakeNextUnassignedTile(position);
    }

    private static Tile CreateTile(TileParams tileParams, Position position)
    {
        var clonedParams = tileParams.Clone();
        clonedParams.Position = position;

        var tile = new Tile(clonedParams);
        tile.Levels[0].Coins = tile.CoinsCount();
        tile.Levels[0].BigCoins = tile.BigCoinsCount();

        return tile;
    }

    /// <summary>
    /// Число монет клетки набора
    /// </summary>
    private static int CoinsCount(TileParams tile) =>
        tile.Type == TileType.Coin ? tile.Code :
        tile.Type == TileType.BigCoin ? tile.Code * Constants.BigCoinValue : 0;

    /// <summary>
    /// Число монет клетки на карте
    /// </summary>
    private static int CoinsCount(Tile tile) =>
        tile.CoinsCount() + tile.BigCoinsCount() * Constants.BigCoinValue;

    /// <summary>
    /// Все клетки суши карты
    /// </summary>
    private IEnumerable<Position> GetAllLandPositions()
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
}

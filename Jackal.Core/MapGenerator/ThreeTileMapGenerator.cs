using System;
using System.Collections.Generic;
using Jackal.Core.Domain;

namespace Jackal.Core.MapGenerator;

/// <summary>
/// Нижняя береговая линия firstTile,
/// следующая линия secondTile,
/// остальные все клетки thirdTile
/// </summary>
public class ThreeTileMapGenerator(
    TileParams firstTileParams,
    TileParams secondTileParams,
    TileParams thirdTileParams,
    int totalCoins = 1,
    List<TileParams>? unassignedTiles = null
) : IMapGenerator
{
    private readonly Dictionary<Position, Tile> _tiles = new();

    public int MapId => 777;

    public string TilesPackName => "unit-test";

    public int TotalCoins { get; private set; } = totalCoins;

    public Tile GetNext(Position position)
    {
        if (!_tiles.ContainsKey(position))
        {
            var tileParams = position.Y switch
            {
                1 => firstTileParams,
                2 => secondTileParams,
                _ => thirdTileParams
            };

            _tiles[position] = CreateTile(tileParams, position);
        }

        return _tiles[position];
    }

    private static Tile CreateTile(TileParams tileParams, Position position)
    {
        tileParams.Position = position;

        var tile = new Tile(tileParams);
        tile.Levels[0].Coins = tile.CoinsCount();
        tile.Levels[0].BigCoins = tile.BigCoinsCount();

        return tile;
    }

    public void Swap(Position from, Position to)
    {
        // инициализируем клетки, если их нет
        GetNext(from);
        GetNext(to);

        // меняем сгенерированные клетки местами
        var fromTile = _tiles[from];
        var toTile = _tiles[to];

        _tiles[from] = new Tile(from, toTile);
        _tiles[from].Levels[0].Coins = toTile.Coins;
        _tiles[from].Levels[0].BigCoins = toTile.BigCoins;

        _tiles[to] = new Tile(to, fromTile);
        _tiles[to].Levels[0].Coins = fromTile.Coins;
        _tiles[to].Levels[0].BigCoins = fromTile.BigCoins;
    }

    /// <summary>
    /// Остались ли нераспределенные клетки в колоде
    /// </summary>
    public bool HasUnassignedTiles => unassignedTiles is { Count: > 0 };

    /// <summary>
    /// Взять следующую нераспределенную клетку колоды
    /// и привязать её к позиции на карте
    /// </summary>
    public Tile TakeNextUnassignedTile(Position position)
    {
        if (unassignedTiles is not { Count: > 0 })
            throw new Exception("No unassigned tiles");

        var tileParams = unassignedTiles[0];
        unassignedTiles.RemoveAt(0);

        var tile = CreateTile(tileParams, position);
        _tiles[position] = tile;
        TotalCoins += tile.CoinsCount() + tile.BigCoinsCount() * Constants.BigCoinValue;

        return tile;
    }
}
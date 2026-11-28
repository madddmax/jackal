using System;
using System.Collections.Generic;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;

namespace Jackal.Tests2;

/// <summary>
/// Генератор карты с заданными клетками, остальные клетки земли пустые
/// </summary>
public class FixedMapGenerator(Dictionary<Position, TileParams> tiles, List<TileParams> unassignedTiles) : IMapGenerator
{
    public int MapId => 1;

    public string TilesPackName => "unit-test";

    public int TotalCoins { get; private set; } = 1;

    public void SetTile(Position position, TileParams tileParams) => tiles[position] = tileParams;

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

    public bool HasUnassignedTiles => unassignedTiles.Count > 0;

    public Tile TakeNextUnassignedTile(Position position)
    {
        if (unassignedTiles.Count == 0)
            throw new NotSupportedException("No unassigned tiles");

        var tileParams = unassignedTiles[0];
        unassignedTiles.RemoveAt(0);
        tiles[position] = tileParams;

        TotalCoins += tileParams.Type == TileType.Coin ? tileParams.Code : 0;
        TotalCoins += tileParams.Type == TileType.BigCoin ? tileParams.Code * Constants.BigCoinValue : 0;

        return GetNext(position);
    }
}

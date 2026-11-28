using System.Collections.Generic;
using Jackal.Core.Domain;

namespace Jackal.Core.MapGenerator;

/// <summary>
/// Все клетки oneTileParams
/// </summary>
public class OneTileMapGenerator(
    TileParams oneTileParams,
    List<TileParams>? unassignedTiles = null
) : IMapGenerator
{
    private readonly ThreeTileMapGenerator _mapGenerator =
        new(oneTileParams, oneTileParams, oneTileParams, unassignedTiles: unassignedTiles);

    public int MapId => _mapGenerator.MapId;

    public string TilesPackName => _mapGenerator.TilesPackName;

    public int TotalCoins => _mapGenerator.TotalCoins;

    public Tile GetNext(Position position) => _mapGenerator.GetNext(position);

    public void Swap(Position from, Position to) => _mapGenerator.Swap(from, to);

    public bool HasUnassignedTiles => _mapGenerator.HasUnassignedTiles;

    public Tile TakeNextUnassignedTile(Position position) => _mapGenerator.TakeNextUnassignedTile(position);
}

using Jackal.Core.Domain;
using System.Linq;

namespace Jackal.Core;

public static class TileExtension
{
    public static int CoinsCount(this Tile tile) =>
        tile.Type == TileType.Coin ? tile.Code : 0;
    
    public static int BigCoinsCount(this Tile tile) =>
        tile.Type == TileType.BigCoin ? tile.Code : 0;
    
    public static int RumBottlesCount(this Tile tile) =>
        tile.Type == TileType.RumBottle ? tile.Code : 0;

    public static int ArrowsCount(this Tile tile) =>
        tile.Type == TileType.Arrow ? ArrowsCodesHelper.GetExitDeltas(tile.Code).Count() : 0;
}
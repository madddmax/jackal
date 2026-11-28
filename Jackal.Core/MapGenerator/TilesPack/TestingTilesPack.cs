using Jackal.Core.Domain;

namespace Jackal.Core.MapGenerator.TilesPack;

/// <summary>
/// Игровой набор для тестирования,
/// состав клеток полностью совпадает с расширенным набором
/// </summary>
public class TestingTilesPack : ITilesPack
{
    /// <summary>
    /// 120 клеток
    /// </summary>
    public TileParams[] AllTiles { get; } = new ExtendedTilesPack().AllTiles;
}

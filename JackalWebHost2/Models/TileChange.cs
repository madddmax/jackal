using Jackal.Core.Domain;

namespace JackalWebHost2.Models;

public class TileChange
{
    /// <summary>
    /// Тип клетки
    /// </summary>
    public string TileType;
    
    public int Rotate;
    
    public bool IsUnknown;

    public LevelChange[] Levels;

    /// <summary>
    /// Исходное число монет на клетке (сколько лежало до того, как пираты стали их уносить)
    /// </summary>
    public int InitialCoins;

    /// <summary>
    /// Исходное число больших монет на клетке
    /// </summary>
    public int InitialBigCoins;

    public int X;
    public int Y;
}
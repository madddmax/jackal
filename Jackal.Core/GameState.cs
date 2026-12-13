using Jackal.Core.Domain;

namespace Jackal.Core;

/// <summary>
/// Состояние игры
/// </summary>
public class GameState
{
    /// <summary>
    /// Данные игры: карта + информация о командах
    /// </summary>
    public Board Board;
    
    /// <summary>
    /// Доступные ходы
    /// </summary>
    public Move[] AvailableMoves;
    
    /// <summary>
    /// ИД команды пиратов чей ход
    /// </summary>
    public int TeamId;
    
    /// <summary>
    /// ИД пользователя чей ход
    /// </summary>
    public long UserId;
    
    /// <summary>
    /// Имя игрока (пользователя/бота) чей ход
    /// </summary>
    public string PlayerName { get; set; }

    /// <summary>
    /// Состояние игры вне карты и команд - для поиска бота вперёд,
    /// null у состояний, построенных вне выбора хода
    /// </summary>
    public GameSearchInfo? SearchInfo;
}
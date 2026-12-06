using Jackal.Core;
using JackalWebHost2.Models.Player;

namespace JackalWebHost2.Models;

public class GameSettings
{
    /// <summary>
    /// Игроки robot/human
    /// </summary>
    public PlayerModel[] Players { get; set; } = null!;
    
    /// <summary>
    /// ИД карты, по нему генерируется расположение клеток
    /// </summary>
    public int? MapId { get; set; }

    /// <summary>
    /// Код секретной карты вида secret-N; если задан, MapId не используется - номер карты знает только сервер
    /// </summary>
    public string? SecretMapId { get; set; }
        
    /// <summary>
    /// Размер стороны карты с учетом воды
    /// </summary>
    public int? MapSize { get; set; }
    
    /// <summary>
    /// Название игрового набора клеток
    /// </summary>
    public string? TilesPackName { get; set; }
    
    /// <summary>
    /// Режим игры
    /// </summary>
    public GameModeType? GameMode { get; set; }
    
    /// <summary>
    /// Стартовое количество пиратов у игрока: 1, 2 или 3; если не задано - 3
    /// </summary>
    public int? PiratesPerPlayer { get; set; }
}
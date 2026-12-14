using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Players;
using System.Text.Json.Serialization;

namespace Jackal.Core.Domain;

/// <summary>
/// Команда пиратов
/// </summary>
public record Team
{
    /// <summary>
    /// ИД команды
    /// </summary>
    public readonly int Id;
    
    /// <summary>
    /// Имя игрока (пользователя/бота)
    /// </summary>
    public readonly string PlayerName;

    /// <summary>
    /// ИД пользователя
    /// </summary>
    public readonly long UserId;
    
    /// <summary>
    /// Позиция корабля
    /// </summary>
    public Position ShipPosition;
    
    /// <summary>
    /// Пираты - бравые ребята
    /// </summary>
    public Pirate[] Pirates;
    
    /// <summary>
    /// ИД команд противников
    /// </summary>
    public int[] EnemyTeamIds;

    /// <summary>
    /// ИД команды союзника
    /// </summary>
    public int? AllyTeamId;
    
    /// <summary>
    /// Монеты на корабле
    /// </summary>
    public int Coins;

    /// <summary>
    /// Бутылки с ромом
    /// </summary>
    public int RumBottles;

    /// <summary>
    /// Команда (или команда-союзник) уже покупала клетку за монету
    /// </summary>
    public bool BuyTileUsed;

    /// <summary>
    /// Время раздумий: в копию карты для разбора изменений не попадает
    /// </summary>
    [JsonIgnore]
    public TimeSpan WasteTime;

    [JsonConstructor]
    public Team(int id, string playerName, long userId, Position shipPosition, Pirate[] pirates)
    {
        Id = id;
        PlayerName = playerName;
        UserId = userId;
        ShipPosition = shipPosition;
        Pirates = pirates;
    }
    
    public Team(int id, IPlayer player, int x, int y, int piratesPerPlayer)
    {
        Id = id;
        ShipPosition = new Position(x, y);
        
        if (player is IHumanPlayer humanPlayer)
        {
            UserId = humanPlayer.UserId;
            PlayerName = humanPlayer.Name;
        }
        else
        {
            UserId = 0;
            PlayerName = player.GetType().Name;
        }
        
        Pirates = new Pirate[piratesPerPlayer];
        for (int i = 0; i < Pirates.Length; i++)
        {
            Pirates[i] = new Pirate(id, new TilePosition(ShipPosition), PirateType.Usual);
        }

        WasteTime = TimeSpan.Zero;
    }

    /// <summary>
    /// Копия команды для поиска бота: пираты дублируются и наполняют карту пиратов -
    /// один и тот же пират лежит и в команде, и на клетке карты,
    /// клетки при копировании берут копии из этой карты
    /// </summary>
    public Team Copy(Dictionary<Pirate, Pirate> pirateClones)
    {
        var clone = this with { };
        clone.Pirates = Pirates
            .Select(pirate =>
            {
                var pirateCopy = pirate with { };
                pirateClones.Add(pirate, pirateCopy);
                return pirateCopy;
            })
            .ToArray();
        return clone;
    }
}
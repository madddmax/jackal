using System;
using System.Collections.Generic;
using System.Linq;

using System.Text.Json.Serialization;

namespace Jackal.Core.Domain;

public record TileLevel(TilePosition Position)
{
    public int Coins;

    public int BigCoins;

    public readonly TilePosition Position = Position;

    public readonly HashSet<Pirate> Pirates = [];

    /// <summary>
    /// Копия уровня для десериализации: все поля приходят из JSON
    /// </summary>
    [JsonConstructor]
    public TileLevel(TilePosition position, int coins, int bigCoins, HashSet<Pirate> pirates)
        : this(position)
    {
        Coins = coins;
        BigCoins = bigCoins;
        Pirates = pirates;
    }

    /// <summary>
    /// Нет ли на уровне пиратов вражеских команд:
    /// герои разных команд могут стоять на одной клетке,
    /// поэтому смотрим на всех пиратов, а не только на первого
    /// </summary>
    public bool HasNoEnemy(int[] enemyTeamIds) => 
        Pirates.All(pirate => !enemyTeamIds.Contains(pirate.TeamId));
    
    public virtual bool Equals(TileLevel? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        return Coins == other.Coins && 
               BigCoins == other.BigCoins &&
               Position.Equals(other.Position) && 
               Pirates.SequenceEqual(other.Pirates);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Position, Pirates);
    }
}
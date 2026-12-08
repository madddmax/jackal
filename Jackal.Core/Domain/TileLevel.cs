using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Jackal.Core.Domain;

public record TileLevel(TilePosition Position)
{
    [JsonProperty]
    public int Coins;
    
    [JsonProperty]
    public int BigCoins;

    [JsonProperty]
    public readonly TilePosition Position = Position;

    [JsonProperty]
    public readonly HashSet<Pirate> Pirates = [];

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
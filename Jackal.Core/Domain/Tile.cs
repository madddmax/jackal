using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Jackal.Core.Domain;

public record Tile
{
	/// <summary>
	/// Позиция
	/// </summary>
	public readonly Position Position;

	/// <summary>
	/// Тип клетки
	/// </summary>
	public readonly TileType Type;
        
	/// <summary>
	/// Код клетки:
	/// задаёт подтип клетки для стрелок,
	/// задаёт количество для клеток с монетами и бутылками
	/// (Пятница может выпить одну бутылку с клетки)
	/// </summary>
	public int Code;

	/// <summary>
	/// Направление клетки (или количество поворотов)
	/// </summary>
	public readonly DirectionType Direction;
		
	/// <summary>
	/// Количество ходов на задерживающей клетке
	/// </summary>
	public readonly int SpinningCount;

	/// <summary>
	/// Уровни клетки (0 - обычный уровень/уровень выхода с клетки)
	/// </summary>
	public readonly List<TileLevel> Levels = [];

	/// <summary>
	/// Использована (например самолет уже взлетал)
	/// </summary>
	public bool Used;
        
	/// <summary>
	/// Количество монет (осторожно влияет на работоспособность разлома)
	/// </summary>
	[JsonIgnore]
	public int Coins => Levels[0].Coins;
	
	/// <summary>
	/// Количество больших монет (осторожно влияет на работоспособность разлома)
	/// </summary>
	[JsonIgnore]
	public int BigCoins => Levels[0].BigCoins;

	/// <summary>
	/// Есть ли монеты хотя бы на одном уровне клетки:
	/// на задерживающей клетке монеты могут лежать не только на нижнем уровне
	/// </summary>
	[JsonIgnore]
	public bool HasCoinsOnAnyLevel => Levels.Any(x => x.Coins > 0 || x.BigCoins > 0);

	/// <summary>
	/// Предлагаю выкинуть пиратов из тайлов,
	/// для отрисовки на задерживающих клетках ввести в
	/// Team->Pirates->Position зачение z
	/// </summary>
	[JsonIgnore]
	public HashSet<Pirate> Pirates => Levels[0].Pirates;

	public Tile()
	{
	}

	/// <summary>
	/// Клетка из JSON для десериализации: все поля приходят целиком,
	/// имена параметров совпадают с именами полей
	/// </summary>
	[JsonConstructor]
	public Tile(Position position, TileType type, int code, DirectionType direction, int spinningCount,
		List<TileLevel> levels, bool used)
	{
		Position = position;
		Type = type;
		Code = code;
		Direction = direction;
		SpinningCount = spinningCount;
		Levels = levels;
		Used = used;
	}

	public Tile(Position position, Tile tile)
	{
		Position = position;
		Type = tile.Type;
		Code = tile.Code;
		Direction = tile.Direction;
		SpinningCount = tile.SpinningCount;
		
		InitLevels();
	}

	public Tile(TileParams tileParams)
	{
		Position = tileParams.Position;
		Type = tileParams.Type;
		Code = tileParams.Code;
		Direction = tileParams.Direction;
		SpinningCount = tileParams.SpinningCount;
		
		InitLevels();
	}

	private void InitLevels()
	{
		int levelsCount = Type == TileType.Spinning ? SpinningCount : 1;
		for (int level = 0; level < levelsCount; level++)
		{
			var tileLevel = new TileLevel(new TilePosition(Position, level));
			Levels.Add(tileLevel);
		}
	}

	public bool HasNoEnemy(int[] enemyTeamIds) => 
		Levels[0].HasNoEnemy(enemyTeamIds);

	/// <summary>
	/// Копия клетки для поиска бота:
	/// монеты, флаги и пираты дублируются, пираты заменяются на копии по карте.
	/// В игре одна и та же клетка лежит и в карте, и в генераторе -
	/// их копии независимы, при открытии клетка подставляется из генератора заново
	/// </summary>
	public Tile Copy(Dictionary<Pirate, Pirate> pirateClones)
	{
		var clone = new Tile(Position, this)
		{
			Used = Used
		};

		for (int level = 0; level < Levels.Count; level++)
		{
			var source = Levels[level];
			var target = clone.Levels[level];
			target.Coins = source.Coins;
			target.BigCoins = source.BigCoins;

			foreach (var pirate in source.Pirates)
			{
				target.Pirates.Add(pirateClones[pirate]);
			}
		}

		return clone;
	}
	
	public virtual bool Equals(Tile? other)
	{
		if (ReferenceEquals(null, other)) return false;
		if (ReferenceEquals(this, other)) return true;
		return Position.Equals(other.Position) && 
		       Type == other.Type && 
		       Code == other.Code && 
		       Direction == other.Direction && 
		       SpinningCount == other.SpinningCount && 
		       Levels.SequenceEqual(other.Levels) && 
		       Used == other.Used;
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(Position, (int)Type, Code, (int)Direction, SpinningCount, Levels);
	}
}
using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator.TilesPack;

namespace Jackal.Core.MapGenerator;

public class RandomMapGenerator : IMapGenerator
{
    private readonly Random _rand;
    private readonly Dictionary<Position,Tile> _tiles;
    private readonly List<TileParams> _unassignedTiles;

    public int MapId { get; }

    public string TilesPackName { get; }

    public int TotalCoins { get; private set; }

    public RandomMapGenerator(int mapId, int mapSize, string? tilesPackName = null)
    {
        MapId = mapId;
        _rand = new Random(mapId + 5000000);

        TilesPackName = TilesPackFactory.CheckName(tilesPackName);
        var pack = TilesPackFactory.Create(tilesPackName);

        // колода нераспределенных клеток - остаток набора после раздачи на карту, тасуется в конце конструктора
        var deck = pack.AllTiles.ToList();
        var selectedTiles = PullOut(_rand, mapSize, pack, deck);
        _unassignedTiles = deck;

        // тестовый набор - фиксированная раскладка клеток у мест высадки команд
        var isTestingLayout = TilesPackName == TilesPackFactory.Testing && mapSize >= 7;
        if (isTestingLayout)
        {
            // клетки раскладки должны быть на карте, а не в колоде нераспределенных клеток
            EnsureTestingLayoutTiles(selectedTiles, deck);
        }

        var shuffledTiles = Shuffle(selectedTiles);

        var positions = GetAllEarth(mapSize).ToList();

        if (shuffledTiles.Count != positions.Count)
            throw new Exception("Wrong tiles pack count");

        _tiles = InitTiles(shuffledTiles, positions);

        if (isTestingLayout)
        {
            ApplyTestingLayout(mapSize);
        }

        // колода тасуется последними обращениями к генератору,
        // чтобы не менять раздачу и повороты клеток карты
        _unassignedTiles = Shuffle(_unassignedTiles);
    }

    /// <summary>
    /// Копия генератора для поиска бота: карта и колода дублируются,
    /// пираты на клетках заменяются на копии по карте.
    /// Рандом после раскладки нужен только для поворота покупаемых клеток - копия начинает свой сеанс
    /// </summary>
    internal RandomMapGenerator Copy(Dictionary<Pirate, Pirate> pirateClones)
    {
        var tiles = _tiles.ToDictionary(pair => pair.Key, pair => pair.Value.Copy(pirateClones));
        return new RandomMapGenerator(MapId, TilesPackName, TotalCoins, tiles, [.. _unassignedTiles]);
    }

    private RandomMapGenerator(int mapId, string tilesPackName, int totalCoins,
        Dictionary<Position, Tile> tiles, List<TileParams> unassignedTiles)
    {
        MapId = mapId;
        TilesPackName = tilesPackName;
        TotalCoins = totalCoins;
        _rand = new Random(mapId);
        _tiles = tiles;
        _unassignedTiles = unassignedTiles;
    }

    private List<TileParams> PullOut(Random rand, int mapSize, ITilesPack pack, List<TileParams> deck)
    {
        var landSize = mapSize - 2;
        var totalTiles = landSize * landSize - 4;
        var list = new List<TileParams>(totalTiles);

        // клетки набора должны покрывать всю сушу карты
        if (pack.AllTiles.Length < totalTiles)
            throw new Exception("Wrong tiles pack count");

        // выбираем обязательную первую клетку набора:
        // сундук с 1 монетой, а в наборе all-gold - большая монета
        var chest = pack.AllTiles[0];
        list.Add(chest);
        deck.Remove(chest);
        TotalCoins += CoinsCount(chest);

        for (var i = 1; i < totalTiles; i++)
        {
            // неразобранные клетки набора занимают слоты набора с 1-го по last включительно
            var last = pack.AllTiles.Length - i;
            var index = rand.Next(1, last + 1);
            var tileParam = pack.AllTiles[index];
            list.Add(tileParam);
            deck.Remove(tileParam);
            TotalCoins += CoinsCount(tileParam);

            // сдвигаем оставшиеся клетки в наборе, последнюю ставим на место выбранной
            pack.AllTiles[index] = pack.AllTiles[last];
        }

        // если сгенерилась одна дыра на карту - то заменяем её на пустую клетку
        var holeTilesCount = list.Count(x => x.Type == TileType.Hole);
        if (holeTilesCount == 1)
        {
            var hole = list.First(x => x.Type == TileType.Hole);
            list.Remove(hole);
            list.Add(TileParams.Empty());
        }

        return list;
    }

    /// <summary>
    /// Типы клеток фиксированной раскладки тестового набора у мест высадки команд
    /// </summary>
    private static readonly TileType[] TestingLayoutTiles =
    [
        TileType.Friday, TileType.Airplane, TileType.RumBottle, TileType.RumBottle,
        TileType.RumBarrel, TileType.RumBarrel,
        TileType.Cannabis, TileType.Missioner, TileType.Lighthouse,
        TileType.Hole, TileType.Hole, TileType.Ice, TileType.Arrow
    ];

    /// <summary>
    /// Гарантирует, что клетки нужных типов для фиксированной раскладки
    /// оказались среди выбранных на карту, а не остались в колоде нераспределенных клеток.
    /// Обмен идет на клетки без монет, поэтому число монет на карте не меняется
    /// </summary>
    private void EnsureTestingLayoutTiles(List<TileParams> selected, List<TileParams> deck)
    {
        foreach (var type in TestingLayoutTiles.Distinct())
        {
            var requiredCount = TestingLayoutTiles.Count(x => x == type);
            while (selected.Count(x => x.Type == type) < requiredCount)
            {
                var fromDeck = deck.First(x => x.Type == type);
                deck.Remove(fromDeck);

                // клетку для обмена выбираем без монет и не из клеток раскладки
                var victimIndex = selected.FindIndex(x => TestingLayoutTiles.Contains(x.Type) == false && CoinsCount(x) == 0);

                // клеток вне раскладки без монет не хватило (маленькая карта) - меняем лишнюю клетку раскладки
                if (victimIndex < 0)
                {
                    victimIndex = selected.FindIndex(x => IsSurplusLayoutTile(selected, x.Type));
                }

                // лишних клеток раскладки нет - меняем любую клетку вне раскладки
                if (victimIndex < 0)
                {
                    victimIndex = selected.FindIndex(x => TestingLayoutTiles.Contains(x.Type) == false);
                }

                TotalCoins -= CoinsCount(selected[victimIndex]);
                deck.Add(selected[victimIndex]);
                selected[victimIndex] = fromDeck;
            }
        }
    }

    /// <summary>
    /// Клетка раскладки, которых на карте больше, чем нужно для раскладки
    /// </summary>
    private static bool IsSurplusLayoutTile(List<TileParams> selected, TileType type) =>
        TestingLayoutTiles.Contains(type) &&
        selected.Count(x => x.Type == type) > TestingLayoutTiles.Count(x => x == type);

    /// <summary>
    /// Число монет на клетке набора
    /// </summary>
    private static int CoinsCount(TileParams tile) =>
        tile.Type == TileType.Coin ? tile.Code :
        tile.Type == TileType.BigCoin ? tile.Code * Constants.BigCoinValue : 0;

    /// <summary>
    /// Фиксированная раскладка тестового набора у мест высадки команд.
    /// Клетки меняются местами со случайными клетками карты,
    /// поэтому состав набора и число монет не меняются
    /// </summary>
    private void ApplyTestingLayout(int mapSize)
    {
        var mid = (mapSize - 1) / 2;
        var layoutTiles = new HashSet<Position>();

        // 1-я команда (нижний берег): Пятница на высадке,
        // рядом по берегу бутылка рома с одной стороны и бочка рома с другой,
        // самолет на клетку ближе к центру
        PlaceTile(layoutTiles, TileType.Friday, new Position(mid, 1));
        PlaceTile(layoutTiles, TileType.RumBottle, new Position(mid - 1, 1));
        PlaceTile(layoutTiles, TileType.RumBarrel, new Position(mid + 1, 1));
        PlaceTile(layoutTiles, TileType.Airplane, new Position(mid, 2));

        // 2-я команда (левый берег): маяк на высадке, и две пещеры рядом по берегу
        PlaceTile(layoutTiles, TileType.Lighthouse, new Position(1, mid));
        PlaceTile(layoutTiles, TileType.Hole, new Position(1, mid - 1));
        PlaceTile(layoutTiles, TileType.Hole, new Position(1, mid + 1));

        // 3-я команда (верхний берег): миссионер на высадке,
        // рядом по берегу бутылка рома с одной стороны и бочка рома с другой
        PlaceTile(layoutTiles, TileType.Missioner, new Position(mid, mapSize - 2));
        PlaceTile(layoutTiles, TileType.RumBottle, new Position(mid - 1, mapSize - 2));
        PlaceTile(layoutTiles, TileType.RumBarrel, new Position(mid + 1, mapSize - 2));

        // 4-я команда (правый берег): трава на высадке, рядом лед и стрелка 
        PlaceTile(layoutTiles, TileType.Cannabis, new Position(mapSize - 2, mid));
        PlaceTile(layoutTiles, TileType.Ice, new Position(mapSize - 2, mid - 1));
        PlaceTile(layoutTiles, TileType.Arrow, new Position(mapSize - 2, mid + 1));
    }

    /// <summary>
    /// Поставить клетку заданного типа в указанную позицию,
    /// поменяв её местами с такой же клеткой в другом месте карты
    /// </summary>
    private void PlaceTile(HashSet<Position> layoutTiles, TileType type, Position target)
    {
        if (_tiles[target].Type == type)
        {
            layoutTiles.Add(target);
            return;
        }

        // источник ищем вне клеток, уже занятых раскладкой
        var source = _tiles.First(pair => pair.Value.Type == type && layoutTiles.Contains(pair.Key) == false).Key;
        Swap(source, target);
        layoutTiles.Add(target);
    }

    private List<TileParams> Shuffle(IEnumerable<TileParams> defs)
    {
        return defs
            .Select(x => new {Def = x, Number = _rand.NextDouble()})
            .OrderBy(x => x.Number)
            .Select(x => x.Def)
            .ToList();
    }
    
    private static IEnumerable<Position> GetAllEarth(int mapSize)
    {
        for (int x = 1; x <= mapSize - 2; x++)
        {
            for (int y = 1; y <= mapSize - 2; y++)
            {
                Position val = new Position(x, y);
                if (Utils.InCorners(val, 1, mapSize - 2) == false)
                {
                    yield return val;
                }
            }
        }
    }
    
    private Dictionary<Position, Tile> InitTiles(List<TileParams> pack, List<Position> positions)
    {
        var tiles = new Dictionary<Position, Tile>();

        foreach (var info in pack.Zip(positions, (def, position) => new {Def = def, Position = position}))
        {
            tiles.Add(info.Position, CreateTile(info.Def, info.Position));
        }

        return tiles;
    }

    private Tile CreateTile(TileParams def, Position position)
    {
        var tempDef = def.Clone();
        if (tempDef.Type != TileType.Spinning &&
            tempDef.Type != TileType.Coin &&
            tempDef.Type != TileType.BigCoin &&
            tempDef.Type != TileType.Ice)
        {
            // клетки не указанные в условии - вращаем при отображении на карте
            tempDef.Direction = (DirectionType)_rand.Next(4);
        }

        if (tempDef.Type is TileType.Arrow)
        {
            for (var j = 1; j <= (int)tempDef.Direction; j++)
            {
                tempDef.Code = ArrowsCodesHelper.DoRotate(tempDef.Code);
            }
        }

        tempDef.Position = position;

        var tile = new Tile(tempDef);
        tile.Levels[0].Coins = tile.CoinsCount();
        tile.Levels[0].BigCoins = tile.BigCoinsCount();

        return tile;
    }

    public Tile GetNext(Position position) => _tiles[position];

    public void Swap(Position from, Position to)
    {
        // меняем сгенерированные клетки местами
        var fromTile = _tiles[from];
        var toTile = _tiles[to];

        _tiles[from] = new Tile(from, toTile);
        _tiles[from].Levels[0].Coins = toTile.Coins;
        _tiles[from].Levels[0].BigCoins = toTile.BigCoins;

        _tiles[to] = new Tile(to, fromTile);
        _tiles[to].Levels[0].Coins = fromTile.Coins;
        _tiles[to].Levels[0].BigCoins = fromTile.BigCoins;
    }

    /// <summary>
    /// Остались ли нераспределенные клетки в колоде
    /// </summary>
    public bool HasUnassignedTiles => _unassignedTiles.Count > 0;

    /// <summary>
    /// Взять следующую нераспределенную клетку колоды
    /// и привязать её к позиции на карте
    /// </summary>
    public Tile TakeNextUnassignedTile(Position position)
    {
        if (_unassignedTiles.Count == 0)
            throw new Exception("No unassigned tiles");

        var def = _unassignedTiles[0];
        _unassignedTiles.RemoveAt(0);

        var tile = CreateTile(def, position);
        _tiles[position] = tile;
        TotalCoins += tile.CoinsCount() + tile.BigCoinsCount() * Constants.BigCoinValue;

        return tile;
    }
}
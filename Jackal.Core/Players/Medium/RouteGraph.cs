using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Players.Medium;

/// <summary>
/// Результат поиска по графу: расстояния до ближайшего источника и сам источник
/// </summary>
/// <param name="Distance">Число ходов от клетки до ближайшего источника, бесконечность - пути нет</param>
/// <param name="Source">Номер источника, к которому от клетки ближе всего, -1 - пути нет</param>
internal readonly record struct RouteSearch(double[] Distance, int[] Source);

/// <summary>
/// Граф перемещений пирата команды по карте: вершины - клетки, где пират может оказаться к концу хода,
/// рёбра - ходы с ценой в ходах. Строится один раз за ход по открытым клеткам:
/// закрытые клетки считаются обычной землёй, что под ними, бот не знает
/// </summary>
internal sealed class RouteGraph
{
    private static readonly (int X, int Y)[] Deltas =
        [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)];

    private static readonly (int X, int Y)[] KnightDeltas =
        [(-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1)];

    private readonly Board _board;
    private readonly int _mapSize;
    private readonly bool _withCoin;
    private readonly int[] _enemyTeamIds;
    private readonly int _ownShipNode;
    private readonly bool _hasRescuer;
    private readonly HashSet<Position> _ownShips = [];

    /// <summary>
    /// Обратные рёбра: в узел можно прийти из узла. Хватает обратных - все поиски идут от цели,
    /// чтобы узнать, откуда и за сколько ходов до неё можно дойти
    /// </summary>
    private readonly List<(int Node, double Cost)>[] _incoming;

    /// <param name="board">Игровое поле</param>
    /// <param name="teamId">ИД команды пирата</param>
    /// <param name="withCoin">Пират несёт монету: закрытые клетки не открывает</param>
    /// <param name="ownShip">Где стоит корабль команды: иначе текущая клетка корабля.
    /// Другая клетка подставляется, когда проверяется ход кораблём</param>
    public RouteGraph(Board board, int teamId, bool withCoin, Position? ownShip = null)
    {
        _board = board;
        _mapSize = board.MapSize;
        _withCoin = withCoin;

        var team = board.Teams[teamId];
        _enemyTeamIds = team.EnemyTeamIds ?? [];

        // ловушка проходима, если кроме зашедшего есть кому его выручить
        _hasRescuer = team.Pirates.Count(pirate => pirate.IsActive) >= 2;
        var shipPosition = ownShip ?? team.ShipPosition;
        _ownShips.Add(shipPosition);
        if (team.AllyTeamId.HasValue)
        {
            _ownShips.Add(board.Teams[team.AllyTeamId.Value].ShipPosition);
        }

        _ownShipNode = Node(shipPosition);
        int nodesCount = _mapSize * _mapSize;
        _incoming = new List<(int Node, double Cost)>[nodesCount];
        for (int i = 0; i < nodesCount; i++)
        {
            _incoming[i] = [];
        }

        Build();
    }

    public int Node(Position position) => position.Y * _mapSize + position.X;

    public Position Position(int node) => new(node % _mapSize, node / _mapSize);

    /// <summary>
    /// Сколько ходов нужно пирату из каждой клетки, чтобы дойти до ближайшего источника
    /// </summary>
    /// <param name="sources">Источники с начальной ценой пути до них</param>
    /// <param name="edgeScale">Множитель цены ребра: нужен, чтобы свалить в одно число длину пути и ценность цели</param>
    public RouteSearch DistanceTo(IReadOnlyList<(Position Position, double Cost)> sources, double edgeScale = 1.0)
    {
        int nodesCount = _incoming.Length;
        var distance = new double[nodesCount];
        Array.Fill(distance, double.PositiveInfinity);
        var source = new int[nodesCount];
        Array.Fill(source, -1);

        var queue = new PriorityQueue<int, double>();
        for (int i = 0; i < sources.Count; i++)
        {
            int node = Node(sources[i].Position);
            if (sources[i].Cost < distance[node])
            {
                distance[node] = sources[i].Cost;
                source[node] = i;
                queue.Enqueue(node, sources[i].Cost);
            }
        }

        // идём по обратным рёбрам: так для каждой клетки получается путь до источника, а не от него
        while (queue.TryDequeue(out int node, out double cost))
        {
            if (cost > distance[node])
            {
                continue;
            }

            foreach (var (from, edgeCost) in _incoming[node])
            {
                double newCost = cost + edgeCost * edgeScale;
                if (newCost < distance[from])
                {
                    distance[from] = newCost;
                    source[from] = source[node];
                    queue.Enqueue(from, newCost);
                }
            }
        }

        return new RouteSearch(distance, source);
    }

    private void Build()
    {
        List<int> landNodes = [];
        for (int x = 0; x < _mapSize; x++)
        {
            for (int y = 0; y < _mapSize; y++)
            {
                if (IsOffMap(x, y))
                {
                    continue;
                }

                var tileType = _board.Map[x, y].Type;
                if (tileType != TileType.Water && IsPassThrough(tileType) == false)
                {
                    landNodes.Add(Node(new Position(x, y)));
                }
            }
        }

        for (int x = 0; x < _mapSize; x++)
        {
            for (int y = 0; y < _mapSize; y++)
            {
                if (IsOffMap(x, y))
                {
                    continue;
                }

                var tile = _board.Map[x, y];
                if (tile.Type == TileType.Water)
                {
                    if (_ownShips.Contains(new Position(x, y)))
                    {
                        AddDisembarkEdges(x, y);
                    }
                    else if (_withCoin == false && IsEnemyShip(new Position(x, y)) == false)
                    {
                        // с монетой в воде не проплывёшь - она тонет
                        AddSwimEdges(x, y);
                    }

                    continue;
                }

                switch (tile.Type)
                {
                    case TileType.Balloon when _withCoin == false:
                        // без монеты шар уносит пирата на его корабль
                        AddEdge(Node(new Position(x, y)), _ownShipNode, 0);
                        break;
                    case TileType.Airplane when tile.Used == false:
                        AddFlightEdges(x, y, landNodes);
                        break;
                }

                // на проходной клетке пират не остаётся: она уносит его дальше
                if (IsPassThrough(tile.Type) == false)
                {
                    int from = Node(new Position(x, y));
                    foreach (var (dx, dy) in Deltas)
                    {
                        int nextX = x + dx;
                        int nextY = y + dy;
                        if (IsOffMap(nextX, nextY) == false)
                        {
                            AddStepEdges(from, nextX, nextY, _board.Map[nextX, nextY], dx, dy);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Клетка за пределами поля: за краем карты или в углу, куда хода нет
    /// </summary>
    private bool IsOffMap(int x, int y) =>
        x < 0 || x >= _mapSize || y < 0 || y >= _mapSize ||
        (x == 0 || x == _mapSize - 1) && (y == 0 || y == _mapSize - 1);

    /// <summary>
    /// Клетки, с которых пират уносится дальше тем же ходом
    /// </summary>
    private static bool IsPassThrough(TileType type) =>
        type is TileType.Arrow or TileType.Ice or TileType.Horse or TileType.Crocodile
            or TileType.Cannon or TileType.Balloon;

    /// <summary>
    /// Клетка, на которой стоящего врага нельзя атаковать: нападающий погибнет
    /// </summary>
    private bool HasEnemyMissioner(Tile tile) =>
        tile.Levels[0].Pirates.Any(pirate =>
            pirate is { Type: PirateType.Missioner, IsFallen: false } && _enemyTeamIds.Contains(pirate.TeamId));

    private void AddEdge(int from, int to, double cost)
    {
        _incoming[to].Add((from, cost));
    }

    /// <summary>
    /// Шаг пирата с клетки на соседнюю
    /// </summary>
    private void AddStepEdges(int from, int x, int y, Tile tile, int dx, int dy)
    {
        switch (tile.Type)
        {
            case TileType.Water:
                // с берега в воду не прыгнуть, на свой или союзный корабль - можно
                if (_ownShips.Contains(new Position(x, y)))
                {
                    AddEdge(from, Node(new Position(x, y)), 1);
                }

                break;

            case TileType.Unknown:
                // закрытую клетку можно открыть только с пустыми руками
                if (_withCoin == false)
                {
                    AddEdge(from, Node(new Position(x, y)), 1);
                }

                break;

            case TileType.Arrow or TileType.Ice or TileType.Horse:
                AddPassThroughEdges(from, x, y, x - dx, y - dy, []);
                break;

            case TileType.Balloon:
                AddEdge(from, Node(new Position(x, y)), 1);
                break;

            case TileType.Cannon:
                // пушка выстреливает в воду с противоположной стороны, с монетой монета тонет
                if (_withCoin == false)
                {
                    var landing = Board.GetCannonFly(tile.Direction, new Position(x, y), _mapSize).Position;
                    if (IsEnemyShip(landing) == false)
                    {
                        AddEdge(from, Node(landing), 1);
                    }
                }

                break;

            // крокодил возвращает пирата на ту же клетку
            case TileType.Crocodile:
                break;

            default:
                AddLandingEdges(from, x, y, tile, 1);
                break;
        }
    }

    /// <summary>
    /// Неиспользованный самолёт: тем же ходом пират улетает в любую клетку острова
    /// </summary>
    private void AddFlightEdges(int x, int y, List<int> landNodes)
    {
        int from = Node(new Position(x, y));
        foreach (int node in landNodes)
        {
            if (node == from)
            {
                continue;
            }

            // с монетой лететь можно только на открытые клетки
            var position = Position(node);
            if (_withCoin && _board.Map[position.X, position.Y].Type == TileType.Unknown)
            {
                continue;
            }

            // перелёт случается в тот же ход, что и заход на самолёт
            AddEdge(from, node, 0);
        }
    }

    /// <summary>
    /// Пирата уносит проходная клетка, на которую он попал с клетки prev
    /// </summary>
    private void AddPassThroughEdges(int from, int x, int y, int prevX, int prevY, HashSet<Position> visited)
    {
        var position = new Position(x, y);
        if (visited.Add(position) == false)
        {
            return;
        }

        var tile = _board.Map[x, y];
        switch (tile.Type)
        {
            case TileType.Arrow:
                foreach (var delta in ArrowsCodesHelper.GetExitDeltas(tile.Code))
                {
                    AddExitEdges(from, x + delta.X, y + delta.Y, x, y, visited);
                }

                break;

            case TileType.Ice:
                // скользим в ту же сторону, откуда приехали
                AddExitEdges(from, 2 * x - prevX, 2 * y - prevY, x, y, visited);
                break;

            case TileType.Horse:
                foreach (var (dx, dy) in KnightDeltas)
                {
                    AddExitEdges(from, x + dx, y + dy, x, y, visited);
                }

                break;

            // крокодил возвращает на предыдущую клетку, но по ней уже проехали
            case TileType.Crocodile:
                break;

            case TileType.Balloon:
                AddEdge(from, Node(position), 1);
                break;

            case TileType.Cannon:
                if (_withCoin == false)
                {
                    var landing = Board.GetCannonFly(tile.Direction, position, _mapSize).Position;
                    if (IsEnemyShip(landing) == false)
                    {
                        AddEdge(from, Node(landing), 1);
                    }
                }

                break;
        }
    }

    /// <summary>
    /// Проходная клетка вынесла пирата на клетку (x, y), а до этого он был на проходной клетке prev
    /// </summary>
    private void AddExitEdges(int from, int x, int y, int prevX, int prevY, HashSet<Position> visited)
    {
        if (IsOffMap(x, y))
        {
            return;
        }

        var tile = _board.Map[x, y];
        switch (tile.Type)
        {
            case TileType.Water:
                if (_ownShips.Contains(new Position(x, y)))
                {
                    AddEdge(from, Node(new Position(x, y)), 1);
                }

                break;

            case TileType.Unknown:
                if (_withCoin == false)
                {
                    AddEdge(from, Node(new Position(x, y)), 1);
                }

                break;

            case TileType.Arrow or TileType.Ice or TileType.Horse or TileType.Crocodile
                or TileType.Balloon or TileType.Cannon:
                AddPassThroughEdges(from, x, y, prevX, prevY, visited);
                break;

            default:
                AddLandingEdges(from, x, y, tile, 1);
                break;
        }
    }

    /// <summary>
    /// Пират останавливается на открытой клетке
    /// </summary>
    private void AddLandingEdges(int from, int x, int y, Tile tile, double cost)
    {
        var position = new Position(x, y);
        switch (tile.Type)
        {
            // людоед съедает
            case TileType.Cannibal:
                break;

            // в ловушке пират сидит, пока свой не наступит на ту же клетку.
            // Проходимо, но с потерей ходов - и только если есть кому выручать
            case TileType.Trap when _hasRescuer:
                AddEdge(from, Node(position), cost + ScoreWeights.TrapDelay);
                break;

            // без выручающего ловушка значит застрять навсегда
            case TileType.Trap:
                break;

            case TileType.Hole:
                // в единственной открытой пещере пират застревает
                if (_board.IsSingleOpenHole(position))
                {
                    break;
                }

                // войдя в пещеру, тем же ходом выходишь из другой свободной пещеры - остаться нельзя
                List<Position> exits = _board.AllTiles(other =>
                        other.Type == TileType.Hole && other.Position != position &&
                        other.HasNoEnemy(_enemyTeamIds))
                    .Select(other => other.Position)
                    .ToList();
                if (exits.Count == 0)
                {
                    AddEdge(from, Node(position), cost);
                }

                foreach (Position exit in exits)
                {
                    AddEdge(from, Node(exit), cost);
                }

                break;

            // с монетой в форт и джунгли не зайти, в форт с противником тоже
            case TileType.Fort or TileType.RespawnFort or TileType.Jungle
                when _withCoin || tile.HasNoEnemy(_enemyTeamIds) == false:
                break;

            // после бочки пират пропускает следующий ход
            case TileType.RumBarrel:
                AddEdge(from, Node(position), cost + 1);
                break;

            // пират оказывается на верхнем уровне и спускается по одному за ход
            case TileType.Spinning:
                AddEdge(from, Node(position), tile.SpinningCount);
                break;

            // карамба уносит всех пиратов на корабли, трава путает очередь: по таким клеткам не ходим
            case TileType.Caramba or TileType.Cannabis when tile.Used == false:
                break;

            default:
                if (HasEnemyMissioner(tile) == false)
                {
                    AddEdge(from, Node(position), cost);
                }

                break;
        }
    }

    /// <summary>
    /// Плавание: за ход на одну клетку воды или на свой корабль.
    /// Через чужой корабль не проплыть - пират погибнет
    /// </summary>
    private void AddSwimEdges(int x, int y)
    {
        int from = Node(new Position(x, y));
        foreach (var (dx, dy) in Deltas)
        {
            int nextX = x + dx;
            int nextY = y + dy;
            if (IsOffMap(nextX, nextY))
            {
                continue;
            }

            var next = new Position(nextX, nextY);
            if (_board.Map[nextX, nextY].Type == TileType.Water && IsEnemyShip(next) == false)
            {
                AddEdge(from, Node(next), 1);
            }
        }
    }

    /// <summary>
    /// Высадка с корабля на берег перед ним
    /// </summary>
    private void AddDisembarkEdges(int x, int y)
    {
        var landing = _board.GetShipLanding(new Position(x, y));
        AddEdge(Node(new Position(x, y)), Node(landing), 1);
    }

    private bool IsEnemyShip(Position position) =>
        _board.Teams.Any(team => _enemyTeamIds.Contains(team.Id) && team.ShipPosition == position);
}

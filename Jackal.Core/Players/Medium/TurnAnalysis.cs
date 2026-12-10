using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Players.Medium;

/// <summary>
/// Монеты на одной клетке
/// </summary>
/// <param name="Position">Клетка</param>
/// <param name="BigCoins">Монет по три</param>
/// <param name="SmallCoins">Обычных монет</param>
internal readonly record struct CoinCell(Position Position, int BigCoins, int SmallCoins)
{
    /// <summary>
    /// Сколько раз нужно сходить за монетами: пират несёт одну
    /// </summary>
    public int Trips => BigCoins + SmallCoins;

    /// <summary>
    /// Ценность монеты заданного по счёту похода: сначала уносим большие
    /// </summary>
    public int Value(int trip) => trip < BigCoins ? Constants.BigCoinValue : 1;
}

/// <summary>
/// Ценность монет для пирата в каждой клетке: лучшая монета с учётом ходов до неё и до корабля
/// </summary>
/// <param name="Values">Ценность по клеткам поля</param>
/// <param name="Best">Лучшая монета для клетки, null - монеты не достать</param>
internal sealed record CoinField(double[] Values, CoinCell?[] Best);

/// <summary>
/// Разбор позиции перед выбором хода: что команде выгодно и где опасно.
/// Считается один раз на обращение к боту и ничего в игре не меняет.
/// Всё считается через графы путей по открытым клеткам: закрытые клетки бот не подглядывает
/// </summary>
internal sealed class TurnAnalysis
{
    /// <summary>
    /// Больше стольких обычных пиратов в команде не бывает - возрождать некуда
    /// </summary>
    private const int MaxUsualPirates = 3;

    /// <summary>
    /// Противника дальше этого расстояния от наших пиратов проверять незачем: за ход ему не дотянуться
    /// </summary>
    private const int EnemyCheckRadius = 5;

    /// <summary>
    /// Во столько шагов по прямой противник ходит дольше реального пути: прямая короче дороги,
    /// и противник не всегда идёт именно за этой монетой
    /// </summary>
    private const double EnemyStepsHandicap = 1.5;

    /// <summary>
    /// Длина пути в ходах и ценность цели сводятся в одно число: ценность × скидка в степени длины
    /// </summary>
    private static readonly double LogDiscount = -Math.Log(ScoreWeights.Discount);

    private static readonly (int X, int Y)[] NeighbourDeltas =
        [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)];

    public Board Board { get; }

    public Team Team { get; }

    public int TeamId { get; }

    public int[] EnemyTeamIds { get; }

    public Position OwnShip { get; }

    public Pirate[] OwnPirates { get; }

    /// <summary>
    /// Ценность закрытой клетки: ожидаемые монеты под ней и новые дороги
    /// </summary>
    public double ExploreValue { get; }

    /// <summary>
    /// Команде есть кого возрождать, а деревня уже открыта
    /// </summary>
    public bool NeedRespawn { get; }

    private readonly int _mapSize;
    private readonly RouteGraph _walkGraph;
    private readonly List<Position> _ships = [];
    private readonly List<Position> _balloons = [];
    private readonly List<Position> _unknownCells = [];
    private readonly List<Position> _respawnForts = [];
    private readonly List<CoinCell> _coins = [];
    private readonly Dictionary<Position, int> _tripsTaken = [];
    private readonly Dictionary<Pirate, CoinField> _coinFields = [];

    /// <summary>
    /// Монеты для пирата вне очереди носильщиков - считаются один раз, когда вся очередь выбрала
    /// </summary>
    private CoinField? _unclaimedCoins;

    private readonly CoinField _allCoins;
    private readonly Pirate[] _carrierOrder;
    private readonly double[] _carryDistance;

    /// <summary>
    /// Число шагов противника по прямой до каждой клетки: монеты, до которых он дойдёт раньше, дешевле
    /// </summary>
    private readonly double[] _enemySteps;

    /// <summary>
    /// Лучшие наши шаги по открытым дорогам до каждой клетки: самый близкий носильщик.
    /// null - активных носильщиков нет, спорить за монеты нечем
    /// </summary>
    private readonly double[]? _ourBestSteps;

    /// <summary>
    /// Доля противника в каждой монете: 1 - монета его, 0 - монета наша, 0.5 - спор пополам
    /// </summary>
    private readonly double[] _enemyCoinShares;

    /// <summary>
    /// Спорные монеты: то, что достанется противнику. Нужны, чтобы оценить, что он теряет от удара
    /// </summary>
    private readonly CoinField _enemyCoins;

    /// <summary>
    /// Ценность разведки в каждой клетке: закрытая клетка с учётом ходов до неё
    /// </summary>
    private readonly double[] _explore;

    /// <summary>
    /// Ценность разведки в открытой только что клетке, по одной на клетку
    /// </summary>
    private readonly Dictionary<Position, double> _exploreAfterOpen = [];

    private double[]? _respawnDistance;

    /// <summary>
    /// Ценность позиции пирата на корабле после каждого возможного сдвига корабля
    /// </summary>
    private Dictionary<Position, ShipOption>? _shipOptions;

    /// <summary>
    /// Клетки, куда за ход может попасть пират противника - рассчитаны по правилам
    /// </summary>
    private readonly HashSet<TilePosition> _threats = [];

    public TurnAnalysis(Board board, int teamId)
    {
        Board = board;
        TeamId = teamId;
        _mapSize = board.MapSize;

        var team = board.Teams[teamId];
        Team = team;
        EnemyTeamIds = team.EnemyTeamIds ?? [];
        OwnShip = team.ShipPosition;
        OwnPirates = team.Pirates;

        _ships.Add(team.ShipPosition);
        if (team.AllyTeamId.HasValue)
        {
            _ships.Add(board.Teams[team.AllyTeamId.Value].ShipPosition);
        }

        bool hasFriday = team.Pirates.Any(pirate => pirate is { Type: PirateType.Friday, IsActive: true });
        int openCoins = 0;
        foreach (var tile in board.AllTiles(_ => true))
        {
            switch (tile.Type)
            {
                case TileType.Balloon:
                    _balloons.Add(tile.Position);
                    break;
                case TileType.Unknown:
                    _unknownCells.Add(tile.Position);
                    break;
                case TileType.RespawnFort:
                    _respawnForts.Add(tile.Position);
                    break;
            }

            // монеты считаем по всем уровням: на задерживающей клетке они лежат и выше
            int coins = tile.Levels.Sum(level => level.Coins);
            int bigCoins = tile.Levels.Sum(level => level.BigCoins);
            openCoins += coins + bigCoins * Constants.BigCoinValue;
            if (IsCoinCell(tile, hasFriday))
            {
                _coins.Add(new CoinCell(tile.Position, bigCoins, coins));
            }
        }

        NeedRespawn = _respawnForts.Count > 0 &&
                      team.Pirates.Count(pirate => pirate.Type == PirateType.Usual) < MaxUsualPirates;

        // ожидаемые монеты под закрытой клеткой: всё неразведанное золото делится на число закрытых клеток
        int shippedCoins = board.Teams.Sum(item => item.Coins);
        int hiddenCoins = Math.Max(0, board.Generator.TotalCoins - shippedCoins - openCoins);
        double coinsPerClosedCell = _unknownCells.Count > 0 ? (double)hiddenCoins / _unknownCells.Count : 0;
        ExploreValue = ScoreWeights.ExploreFactor * coinsPerClosedCell + ScoreWeights.ExploreInfo;

        _enemySteps = FillEnemySteps();

        CalcThreats();

        // пути без монеты (можно открывать закрытые клетки) и пути с монетой (только по открытым)
        _walkGraph = new RouteGraph(board, teamId, withCoin: false);
        var carryGraph = new RouteGraph(board, teamId, withCoin: true);
        List<(Position Position, double Cost)> exits = _ships.Concat(_balloons).Select(position => (position, 0.0)).ToList();
        _carryDistance = carryGraph.DistanceTo(exits).Distance;
        _explore = ExploreField(_walkGraph, exclude: null);
        _allCoins = CoinField(_coins);

        // монеты распределяются между пиратами по очереди: первым выбирает тот, у кого монета ценней
        _carrierOrder = team.Pirates.Where(pirate => pirate.IsActive && CanCarry(pirate)).ToArray();
        Array.Sort(_carrierOrder, (first, second) =>
            _allCoins.Values[Node(second.Position.Position)].CompareTo(_allCoins.Values[Node(first.Position.Position)]));

        // спор за монеты: кто до какой дойдёт раньше. Спорные монеты противника оцениваются
        // отдельным полем - на нашу добычу они не влияют, чтобы не оставлять досягаемое золото
        _ourBestSteps = OurBestSteps();
        _enemyCoinShares = EnemyCoinShares();
        _enemyCoins = CoinField(_coins, sourceShares: _enemyCoinShares);
    }

    public int Node(Position position) => position.Y * _mapSize + position.X;

    public bool IsOwnShip(Position position) => _ships.Contains(position);

    /// <summary>
    /// Пират может носить монеты: миссионер в обычном состоянии не может
    /// </summary>
    public static bool CanCarry(Pirate pirate) => pirate is not { Type: PirateType.Missioner, IsFallen: false };

    /// <summary>
    /// Есть кому вытащить пирата из ловушки: кроме него самого ходит ещё кто-то из команды
    /// </summary>
    public bool HasRescuer => OwnPirates.Count(pirate => pirate.IsActive) >= 2;

    /// <summary>
    /// Ценность позиции пирата: лучшее, что он может добыть, с учётом числа ходов до цели.
    /// На корабле учитывается и возможность сдвинуть его: вдруг высадиться иначе не выйдет
    /// </summary>
    public double Potential(Pirate pirate, Position cell)
    {
        if (cell != OwnShip)
        {
            return PotentialAt(cell, CoinValuesFor(pirate));
        }

        // на корабле монеты считаются те же, что и для вариантов сдвига, -
        // иначе соседнее положение корабля всегда казалось бы лучше текущего
        return WithShipOptions(PotentialAt(cell, _allCoins));
    }

    private double PotentialAt(Position cell, CoinField coins)
    {
        int node = Node(cell);
        return WithRespawn(Math.Max(coins.Values[node], _explore[node]), node);
    }

    /// <summary>
    /// Спорные монеты, достижимые из клетки: столько противник теряет от нашего удара -
    /// он отправляется на корабль, а монеты остаются нам
    /// </summary>
    public double EnemyCoinPotential(Position cell) => _enemyCoins.Values[Node(cell)];

    /// <summary>
    /// Доля противника в каждой монете: наш пират дойдёт первым или возьмёт этим же ходом - монета наша,
    /// противник заметно ближе - монета его, на равных - спор пополам
    /// </summary>
    private double[] EnemyCoinShares()
    {
        var shares = new double[_mapSize * _mapSize];
        Array.Fill(shares, 0.5);
        foreach (var coin in _coins)
        {
            int node = Node(coin.Position);
            double? ourSteps = _ourBestSteps?[node];
            double enemySteps = _enemySteps[node];

            if (ourSteps == null || ourSteps <= 1)
            {
                // возьмём этим же ходом, раньше противника
                shares[node] = 0;
            }
            else if (enemySteps >= ourSteps)
            {
                // мы ближе
                shares[node] = 0;
            }
            else if (enemySteps <= ourSteps - 1.5)
            {
                // он заметно ближе
                shares[node] = 1;
            }
        }

        return shares;
    }

    /// <summary>
    /// Пират на корабле может сдвинуть его: берётся лучшее, что даст любой из сдвигов.
    /// И просто на берег, и после сдвига корабля он попадёт лишь следующим ходом - отсюда скидка:
    /// из-за неё высадка выгодней топтания на месте, а возвращение на корабль без монеты - нет
    /// </summary>
    private double WithShipOptions(double value) =>
        ScoreWeights.Discount * Math.Max(value, BestShipOption());

    private double BestShipOption()
    {
        double bestOption = 0;
        foreach (ShipOption? option in ShipOptions().Values)
        {
            bestOption = Math.Max(bestOption, option.Value);
        }

        return bestOption;
    }

    /// <summary>
    /// Число закрытых клеток рядом с клеткой
    /// </summary>
    public int UnknownNeighboursCount(Position cell) => NeighbourDeltas
        .Count(delta => IsUnknown(new Position(cell.X + delta.X, cell.Y + delta.Y)));

    /// <summary>
    /// Ценность позиции пирата, открывшего закрытую клетку: ближайшая неразведанная клетка теперь другая
    /// </summary>
    public double PotentialAfterOpen(Pirate pirate, Position cell)
    {
        int node = Node(cell);
        return WithRespawn(Math.Max(CoinValuesFor(pirate).Values[node], ExploreAfterOpen(cell)), node);
    }

    /// <summary>
    /// Ценность разведки в клетке, которую пират открывает: сама она закрытой быть перестала,
    /// так что остаётся лучшая из остальных закрытых клеток
    /// </summary>
    private double ExploreAfterOpen(Position cell)
    {
        if (_exploreAfterOpen.TryGetValue(cell, out double value))
        {
            return value;
        }

        value = ExploreField(_walkGraph, cell)[Node(cell)];
        _exploreAfterOpen[cell] = value;
        return value;
    }

    /// <summary>
    /// Ценность разведки по клеткам: каждая закрытая клетка - источник одной и той же ценности.
    /// Один поиск даёт ближайшую закрытую клетку для каждой клетки поля
    /// </summary>
    /// <param name="walkGraph">Граф ходьбы</param>
    /// <param name="exclude">Закрытая клетка, которую не считать - её пират как раз открывает</param>
    private double[] ExploreField(RouteGraph walkGraph, Position? exclude)
    {
        List<(Position Position, double Cost)> sources = [];
        foreach (Position cell in _unknownCells)
        {
            if (cell != exclude)
            {
                sources.Add((cell, -Math.Log(ExploreValue)));
            }
        }

        RouteSearch search = walkGraph.DistanceTo(sources, LogDiscount);
        var values = new double[_mapSize * _mapSize];
        for (int node = 0; node < values.Length; node++)
        {
            if (search.Source[node] >= 0)
            {
                values[node] = Math.Exp(-search.Distance[node]);
            }
        }

        return values;
    }

    /// <summary>
    /// Ценность пирата с монетой в клетке: сколько ходов нести до корабля.
    /// Монета, которую известным путём не доставить, ничего не стоит: иначе пират будет
    /// ходить с ней по кругу. Как только разведка откроет дорогу, монета снова станет ценной
    /// </summary>
    public double CarryValue(Position cell, int coinValue)
    {
        double distance = _carryDistance[Node(cell)];
        return double.IsInfinity(distance) ? 0 : coinValue * Math.Pow(ScoreWeights.Discount, distance);
    }

    /// <summary>
    /// Другие открытые пещеры, где можно оказаться тем же ходом, войдя в пещеру
    /// </summary>
    public List<Position> HoleExits(Position hole) =>
        Board.AllTiles(tile =>
                tile.Type == TileType.Hole && tile.Position != hole && tile.HasNoEnemy(EnemyTeamIds))
            .Select(tile => tile.Position)
            .ToList();

    /// <summary>
    /// Клетку на следующем ходу противника может занять пират противника
    /// </summary>
    public bool IsThreatened(TilePosition cell) =>
        // на свой корабль противник попадает только погибнув
        IsOwnShip(cell.Position) == false && _threats.Contains(cell);

    /// <summary>
    /// Шаги противника по прямой до каждой клетки: до монет, которые он заберёт первым
    /// </summary>
    private double[] FillEnemySteps()
    {
        var steps = new double[_mapSize * _mapSize];
        Array.Fill(steps, double.PositiveInfinity);
        foreach (var team in Board.Teams.Where(item => EnemyTeamIds.Contains(item.Id)))
        {
            foreach (var pirate in team.Pirates.Where(pirate => pirate.IsActive && CanCarry(pirate)))
            {
                var from = pirate.Position.Position;
                for (int node = 0; node < steps.Length; node++)
                {
                    var cell = new Position(node % _mapSize, node / _mapSize);
                    steps[node] = Math.Min(steps[node], EnemyStepsHandicap * Board.Distance(from, cell));
                }
            }
        }

        return steps;
    }

    /// <summary>
    /// Число ходов пирата по открытым дорогам до каждой клетки
    /// </summary>
    private double[] StepsFrom(Position from) => _walkGraph.DistanceTo([(from, 0.0)]).Distance;

    /// <summary>
    /// Лучшие наши шаги до каждой клетки: самый близкий из активных носильщиков
    /// </summary>
    private double[]? OurBestSteps()
    {
        double[]? best = null;
        foreach (var pirate in _carrierOrder)
        {
            double[] steps = StepsFrom(pirate.Position.Position);
            if (best == null)
            {
                best = steps;
                continue;
            }

            for (int node = 0; node < best.Length; node++)
            {
                best[node] = Math.Min(best[node], steps[node]);
            }
        }

        return best;
    }

    /// <summary>
    /// Насколько вырастает ценность позиций команды, если корабль встанет на другую клетку.
    /// Пираты на борту переезжают вместе с кораблём, для остальных меняются пути до монет
    /// </summary>
    public double ShipMoveGain(Position newShip)
    {
        if (ShipOptions().TryGetValue(newShip, out ShipOption? option) == false)
        {
            return 0;
        }

        // после сдвига пираты на борту снова могут лишь высадиться или сдвинуть корабль - тоже за ход
        double newShipValue = ScoreWeights.Discount * option.Value;
        double aboardValue = ScoreWeights.Discount * Math.Max(PotentialAt(OwnShip, _allCoins), BestShipOption());
        double gain = 0;
        foreach (var pirate in OwnPirates.Where(pirate => pirate.IsActive))
        {
            if (pirate.Position.Position == OwnShip)
            {
                gain += newShipValue - aboardValue;
            }
            else
            {
                int node = Node(pirate.Position.Position);
                gain += option.Coins.Values[node] - _allCoins.Values[node];
            }
        }

        return gain;
    }

    /// <summary>
    /// Что даёт каждый возможный сдвиг корабля: пути до монет и до закрытых клеток из его нового положения
    /// </summary>
    private Dictionary<Position, ShipOption> ShipOptions()
    {
        if (_shipOptions != null)
        {
            return _shipOptions;
        }

        _shipOptions = [];
        foreach (var newShip in Board.GetPossibleShipMoves(OwnShip, _mapSize))
        {
            List<Position> newShips = [newShip, .. _ships.Where(position => position != OwnShip)];
            List<(Position Position, double Cost)> newExits = _balloons.Concat(newShips)
                .Select(position => (position, 0.0))
                .ToList();

            var walkGraph = new RouteGraph(Board, TeamId, withCoin: false, ownShip: newShip);
            double[] carryDistance = new RouteGraph(Board, TeamId, withCoin: true, ownShip: newShip)
                .DistanceTo(newExits)
                .Distance;

            // все монеты: сравнение с текущим положением должно быть на равных
            var coins = CoinField(_coins, carryDistance, walkGraph, new Dictionary<Position, int>());
            double explore = ExploreField(walkGraph, exclude: null)[Node(newShip)];

            _shipOptions[newShip] = new ShipOption(coins, Math.Max(coins.Values[Node(newShip)], explore));
        }

        return _shipOptions;
    }

    /// <summary>
    /// Монеты и разведка для пирата на корабле в заданном положении
    /// </summary>
    /// <param name="Coins">Ценность монет по клеткам</param>
    /// <param name="Value">Ценность позиции пирата на самом корабле: лучшее из монет и разведки</param>
    private sealed record ShipOption(CoinField Coins, double Value);

    /// <summary>
    /// Ценность обзора закрытой клетки с маяка: чем ближе она к нашим пиратам, тем полезнее
    /// </summary>
    public double LighthouseValue(Position cell)
    {
        int distance = OwnPirates
            .Where(pirate => pirate.IsActive)
            .Select(pirate => Board.Distance(pirate.Position.Position, cell))
            .DefaultIfEmpty(0)
            .Min();

        return ExploreValue * Math.Pow(ScoreWeights.Discount, distance);
    }

    /// <summary>
    /// Монеты, за которыми ещё можно сходить
    /// </summary>
    public List<CoinCell> AvailableCoins() =>
        _coins.Where(coin => _tripsTaken.GetValueOrDefault(coin.Position) < coin.Trips).ToList();

    private CoinField CoinValuesFor(Pirate pirate)
    {
        if (_coinFields.TryGetValue(pirate, out var field))
        {
            return field;
        }

        // пираты выбирают монеты по очереди: лучшая монета достаётся выбравшему первым
        foreach (var carrier in _carrierOrder)
        {
            if (_coinFields.ContainsKey(carrier))
            {
                continue;
            }

            var coinField = CoinField(AvailableCoins());

            var position = Node(carrier.Position.Position);
            if (coinField.Best[position] is { } best)
            {
                _tripsTaken[best.Position] = _tripsTaken.GetValueOrDefault(best.Position) + 1;
            }

            _coinFields[carrier] = coinField;
            if (carrier == pirate)
            {
                return coinField;
            }
        }

        // этого пирата нет в очереди (не ходит или не носит монеты): ему достаются все не занятые монеты.
        // Считаем после того, как вся очередь выбрала, - и один раз
        _unclaimedCoins ??= CoinField(AvailableCoins());
        return _unclaimedCoins;
    }

    /// <summary>
    /// Ценность лучшей монеты в каждой клетке: монета × скидка в степени (ходов до монеты + ходов до корабля).
    /// В графе это один поиск: источник - монета, начальная цена - её ценность и путь до корабля
    /// </summary>
    /// <param name="coins">Какие монеты считать</param>
    /// <param name="carryDistance">Пути до корабля, по умолчанию - для текущего положения корабля</param>
    /// <param name="walkGraph">Граф ходьбы, по умолчанию - для текущего положения корабля</param>
    /// <param name="trips">Сколько походов за монетами уже занято, по умолчанию - распределение этого хода</param>
    /// <param name="sourceShares">Наша доля в каждой монете, null - монеты целиком наши:
    /// так считаются все монеты для оценки хода</param>
    private CoinField CoinField(
        List<CoinCell> coins,
        double[]? carryDistance = null,
        RouteGraph? walkGraph = null,
        Dictionary<Position, int>? trips = null,
        double[]? sourceShares = null)
    {
        carryDistance ??= _carryDistance;
        walkGraph ??= _walkGraph;
        trips ??= _tripsTaken;

        int nodesCount = _mapSize * _mapSize;
        var values = new double[nodesCount];
        var best = new CoinCell?[nodesCount];

        // монеты, которые не доставить, не считаем
        List<CoinCell> reachableCoins = [];
        List<(Position Position, double Cost)> sources = [];
        foreach (var coin in coins)
        {
            double distance = carryDistance[Node(coin.Position)];
            if (double.IsInfinity(distance))
            {
                continue;
            }

            double value = coin.Value(trips.GetValueOrDefault(coin.Position));
            if (sourceShares != null)
            {
                value *= sourceShares[Node(coin.Position)];
                if (value <= 0)
                {
                    continue;
                }
            }

            reachableCoins.Add(coin);
            sources.Add((coin.Position, -Math.Log(value) + LogDiscount * distance));
        }

        RouteSearch search = walkGraph.DistanceTo(sources, LogDiscount);
        for (int node = 0; node < nodesCount; node++)
        {
            if (search.Source[node] >= 0)
            {
                values[node] = Math.Exp(-search.Distance[node]);
                best[node] = reachableCoins[search.Source[node]];
            }
        }

        return new CoinField(values, best);
    }

    private double WithRespawn(double value, int node)
    {
        if (NeedRespawn == false)
        {
            return value;
        }

        _respawnDistance ??= _walkGraph.DistanceTo(_respawnForts.Select(position => (position, 0.0)).ToList()).Distance;

        return Math.Max(value, ScoreWeights.RespawnValue * Math.Pow(ScoreWeights.Discount, _respawnDistance[node]));
    }

    /// <summary>
    /// Клетки, куда за ход может попасть противник рядом с нашими пиратами.
    /// Пятница и миссионер в обычном состоянии не бьют - их ходы опасности не создают
    /// </summary>
    private void CalcThreats()
    {
        foreach (var enemyTeam in Board.Teams.Where(team => EnemyTeamIds.Contains(team.Id)))
        {
            Position[] ships = ShipsOf(enemyTeam);
            var subTurn = new SubTurnState { DrinkRumBottle = enemyTeam.RumBottles > 0 };
            foreach (var pirate in enemyTeam.Pirates.Where(pirate => pirate.IsActive && CanAttack(pirate)))
            {
                if (IsNearOwnPirates(pirate.Position.Position) == false)
                {
                    continue;
                }

                var task = new AvailableMovesTask(pirate.TeamId, pirate.Position, pirate.Position, pirate.Type,
                    pirate.IsFallen);
                foreach (var move in Board.GetAllAvailableMoves(task, task.Source, task.Prev, subTurn, ships))
                {
                    _threats.Add(move.To);
                }
            }
        }
    }

    /// <summary>
    /// Пират умеет бить чужих: Пятница не дерётся, миссионер в обычном состоянии тоже.
    /// Опасными могут быть только их клетки - наступить на миссионера гибельно
    /// </summary>
    private static bool CanAttack(Pirate pirate) => pirate.Type != PirateType.Friday && CanCarry(pirate);

    private bool IsNearOwnPirates(Position position) =>
        OwnPirates.Any(pirate => Board.Distance(pirate.Position.Position, position) <= EnemyCheckRadius);

    private Position[] ShipsOf(Team team) =>
        team.AllyTeamId.HasValue
            ? [team.ShipPosition, Board.Teams[team.AllyTeamId.Value].ShipPosition]
            : [team.ShipPosition];

    private bool IsUnknown(Position position) => Board.Map[position].Type == TileType.Unknown;

    /// <summary>
    /// Монеты на клетке можно забрать: пират на ней останавливается и не гибнет
    /// </summary>
    private bool IsCoinCell(Tile tile, bool hasFriday)
    {
        if (tile.HasCoinsOnAnyLevel == false)
        {
            return false;
        }

        switch (tile.Type)
        {
            // на этих клетках пират не остаётся - монету взять нельзя
            case TileType.Unknown or TileType.Water or TileType.Arrow or TileType.Ice or TileType.Horse
                or TileType.Crocodile or TileType.Cannon or TileType.Balloon:
                return false;

            // монеты с людоеда может забрать только Пятница
            case TileType.Cannibal:
                return hasFriday;

            // ловушка ловит
            case TileType.Trap:
                return false;

            // в единственную открытую пещеру лучше не попадать, в форт и пещеру с противником не зайти
            case TileType.Hole when Board.IsSingleOpenHole(tile.Position):
                return false;

            case TileType.Fort or TileType.RespawnFort or TileType.Hole
                when tile.HasNoEnemy(EnemyTeamIds) == false:
                return false;

            default:
                return true;
        }
    }
}

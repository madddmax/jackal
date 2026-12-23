using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Players.Medium;

/// <param name="analysis">Разбор позиции</param>
/// <param name="quakeFirstCell">Первая клетка разлома, когда выбирается вторая</param>
/// <param name="useZoneQuakeModel">Модель разлома: true - зональная (полезная клетка в свою зону,
/// вредная - в зону противника), false - старая (уносим вредную клетку подальше от своих)</param>
/// <param name="scoutOpenBonus">Бонус за открытие закрытой клетки, 0 - не учитывать:
/// без бонуса высадка на закрытую клетку высадки соперничает с перестановками корабля на равных</param>
internal sealed class MoveScorer(TurnAnalysis analysis, Position? quakeFirstCell, bool useZoneQuakeModel = true,
    double scoutOpenBonus = 0)
{
    private readonly TurnAnalysis _analysis = analysis;
    private readonly Board _board = analysis.Board;
    private readonly bool _useZoneQuakeModel = useZoneQuakeModel;
    private readonly double _scoutOpenBonus = scoutOpenBonus;

    /// <summary>
    /// Ценность хода: добыча минус риск. У гибельного хода - цена пирата с обратным знаком
    /// </summary>
    public double Score(Move move)
    {
        Board board = _board;

        // особые ходы: воскрешение, обзор с маяка, разлом, сдвиг корабля.
        // Воскрешение стоит столько же, сколько возможность его сделать - ценность клетки деревни
        if (move.WithRespawn)
        {
            return ScoreWeights.RespawnValue;
        }

        if (move.WithLighthouse)
        {
            return _analysis.LighthouseValue(move.To.Position);
        }

        if (move.WithQuakeFirst || move.WithQuakeLast)
        {
            return QuakeScore(move.To.Position);
        }

        if (move.IsShipMoving)
        {
            return ShipMoveScore(move);
        }

        List<Pirate> actors = board.GetMoveActors(_analysis.TeamId, move);
        if (actors.Count == 0)
        {
            return ScoreWeights.DeathScore;
        }

        Pirate actor = actors[0];
        var toTile = board.Map[move.To.Position];

        // гибель: чужой корабль, людоед, атака на миссионера, встреча Пятницы с миссионером.
        // Пятница погибает и на бочке с ромом
        if (board.IsDeathMove(_analysis.Team, actor, move.To) ||
            (toTile.Type == TileType.RumBarrel && actor.Type == PirateType.Friday))
        {
            return ScoreWeights.DeathScore;
        }

        // ценность позиции пирата до и после хода.
        // большая монета - отдельный тип хода, WithCoin его не включает.
        // Пират в ловушке заперт, пока его не выручат: его позиция до хода ничего не стоит,
        // и ход с ромом оценивается всей пользой, которую пират принесёт на свободе
        bool carrying = move.WithCoin || move.WithBigCoin;
        double before = actor.IsInTrap ? 0 : _analysis.Potential(actor, move.From.Position) * LevelFactor(move.From);

        // на неиспользованном самолёте ценность позиции - это лучшая из точек перелёта, и все они уже учтены:
        // без скидки никакой перелёт не даёт прироста, и пират остался бы сидеть в самолёте
        Tile fromTile = board.Map[move.From.Position];
        if (fromTile is { Type: TileType.Airplane, Used: false } && move.WithAirplaneStay == false)
        {
            before *= ScoreWeights.Discount;
        }

        int coinValue = move.WithBigCoin ? Constants.BigCoinValue : 1;
        double gain = 0;
        double after;

        // удар по соперникам на клетке хода: за него награда и потеря спорных монет противником
        double attackGain = AttackGain(move);

        // где пират окажется на самом деле: пушка, шар и корабль уносят его не на ту клетку, что в ходу
        Position landingPosition = move.To.Position;

        if (toTile.Type == TileType.Cannon)
        {
            // пушка выстреливает пирата в воду на противоположной стороне острова, монета при этом тонет
            Position landing = Board.GetCannonFly(toTile.Direction, move.To.Position, board.MapSize).Position;
            landingPosition = landing;
            gain -= carrying ? coinValue : 0;
            after = _analysis.Potential(actor, landing);
        }
        else if (carrying && IsCoinExit(move.To.Position, toTile))
        {
            // монета в копилке: на корабле или через воздушный шар
            gain += coinValue;
            landingPosition = _analysis.OwnShip;
            after = _analysis.Potential(actor, _analysis.OwnShip);
        }
        else if (carrying && toTile.Type == TileType.Water)
        {
            // в воде монета тонет, пират остаётся плыть
            gain -= coinValue;
            after = _analysis.Potential(actor, move.To.Position);
        }
        else if (carrying)
        {
            after = _analysis.CarryValue(move.To.Position, coinValue);
        }
        else if (toTile.Type == TileType.Balloon)
        {
            // шар уносит пирата на корабль
            landingPosition = _analysis.OwnShip;
            after = _analysis.Potential(actor, _analysis.OwnShip);
        }
        else if (toTile.Type == TileType.Unknown)
        {
            // закрытую клетку пират открывает: что под ней, покажет только ход.
            // Из соседних закрытых клеток раньше открываем ту, рядом с которой неразведанного больше -
            // так пират не оставляет за собой одиночных закрытых клеток.
            // Бонус за разведку: без неё высадка на закрытую клетку своей высадки
            // соперничает за ходы с перестановками корабля на равных - и корабль ходит туда-сюда
            double scoutBonus = ScoutBonusNearOwnLanding(move.To.Position);
            gain += scoutBonus +
                    ScoreWeights.ExploreDensityBonus * _analysis.UnknownNeighboursCount(move.To.Position);
            after = _analysis.PotentialAfterOpen(actor, move.To.Position);
        }
        else
        {
            after = _analysis.Potential(actor, move.To.Position);
        }

        // на вертушке пират спускается по уровням, по одному за ход
        after *= LevelFactor(move.To);

        bool entersHole = toTile.Type == TileType.Hole && board.Map[move.From.Position].Type != TileType.Hole;
        if (entersHole)
        {
            if (board.IsSingleOpenHole(move.To.Position))
            {
                // единственная открытая пещера: пират застрянет, пока не откроют вторую
                gain -= ScoreWeights.HolePenalty;
                after = 0;
            }
            else
            {
                // войдя в пещеру, тем же ходом уходишь в другую свободную - остаться нельзя.
                // Если свободных выходов нет, пират остаётся здесь
                List<Position> exits = _analysis.HoleExits(move.To.Position);
                if (exits.Count > 0)
                {
                    after = 0;
                    foreach (Position exit in exits)
                    {
                        after = Math.Max(after,
                            carrying ? _analysis.CarryValue(exit, coinValue) : _analysis.Potential(actor, exit));
                    }
                }
            }
        }

        // топтание на месте: пушка выстрелила обратно, крокодил вернул, шар с корабля унёс на корабль.
        // Пользы нет, а состояние меняют другие ходы
        if (carrying == false && landingPosition == move.From.Position)
        {
            gain -= ScoreWeights.NoOpPenalty;
        }

        switch (toTile.Type)
        {
            case TileType.Trap:
                // своего пирата из ловушки выручаем; сами в ней застрянем, пока не выручат
                double rescued = _analysis.OwnPirates
                    .Where(pirate => pirate.IsInTrap && pirate.Position == move.To)
                    .Sum(pirate => _analysis.Potential(pirate, move.To.Position));
                if (rescued > 0)
                {
                    gain += rescued;
                }
                else if (actor.Type != PirateType.Friday)
                {
                    // Пятница из ловушки выбирается сам. Пират застрянет, пока свой не выручит:
                    // столько ходов он не сможет двигаться, а выручать некому - навсегда
                    if (_analysis.HasRescuer == false)
                    {
                        return ScoreWeights.DeathScore;
                    }

                    after *= Math.Pow(ScoreWeights.Discount, ScoreWeights.TrapDelay);
                }

                break;

            // после бочки пират пропускает следующий ход
            case TileType.RumBarrel:
                after *= ScoreWeights.Discount;
                break;

            // карамба уносит пирата на корабль
            case TileType.Caramba when toTile.Used == false:
                gain -= ScoreWeights.CarambaPenalty;
                after = _analysis.Potential(actor, _analysis.OwnShip);
                break;

            case TileType.Cannabis when toTile.Used == false:
                gain -= ScoreWeights.CannabisPenalty;
                break;

            case TileType.Quake when toTile.Used == false:
                // шаг на разлом даёт лучший обмен с соседними клетками -
                // к выгодному разлому бот сам идёт, к пустому - нет
                gain += QuakeScore(move.To.Position) - ScoreWeights.QuakePenalty;
                break;

            case TileType.Lighthouse when toTile.Used == false:
                gain += ScoreWeights.LighthouseBonus;
                break;

            // новые герои команды
            case TileType.BenGunn when toTile.Used == false:
                gain += ScoreWeights.BenGunnBonus;
                break;

            case TileType.Friday or TileType.Missioner when toTile.Used == false:
                gain += ScoreWeights.HeroBonus;
                break;

            case TileType.RumBottle when toTile.Used == false:
                gain += ScoreWeights.RumBottleBonus * toTile.Code;
                break;

            case TileType.Airplane when toTile.Used == false && move.From.Position != move.To.Position:
                gain += ScoreWeights.AirplaneBonus;
                break;
        }

        gain += attackGain;

        if (move.WithRumBottle)
        {
            gain -= ScoreWeights.RumCost;
        }

        // отказ от полёта: ход потрачен, а самолёт мог унести пирата
        if (move.WithAirplaneStay)
        {
            gain -= ScoreWeights.AirplaneStayPenalty;
        }

        // опасность проверяем там, где пират окажется к ходу противника:
        // шар уносит его на корабль, пушка - в воду, из пещеры он тем же ходом выйдет -
        // и сама клетка хода уже не важна
        if (entersHole == false && _analysis.IsThreatened(new TilePosition(landingPosition, move.To.Level)))
        {
            // пират с монетой в опасной клетке рискует и монетой
            gain -= ScoreWeights.ThreatPenalty +
                    (carrying ? coinValue * ScoreWeights.ThreatCarryFactor : 0);
        }

        return gain + after - before;
    }

    /// <summary>
    /// Монета покидает поле: доставлена на корабль или улетает на воздушном шаре
    /// </summary>
    private bool IsCoinExit(Position position, Tile tile) =>
        tile.Type == TileType.Balloon || (tile.Type == TileType.Water && _analysis.IsOwnShip(position));

    /// <summary>
    /// До выхода с вертушки пират спускается по уровням, по одному за ход
    /// </summary>
    private static double LevelFactor(TilePosition cell) =>
        cell.Level > 0 ? Math.Pow(ScoreWeights.Discount, cell.Level) : 1;

    /// <summary>
    /// Удар по противнику: его пират отправляется на корабль, а Пятница переходит к нам.
    /// Битый пират теряет спорные монеты - те, что успел бы взять раньше нас
    /// </summary>
    private double AttackGain(Move move)
    {
        // в джунглях не дерутся
        if (_board.Map[move.To.Position].Type == TileType.Jungle)
        {
            return 0;
        }

        // монеты, которые забрал бы ударенный пират: наша доля в них и так наша
        double potential = _analysis.EnemyCoinPotential(move.To.Position);

        double gain = 0;
        foreach (var enemy in _board.Map[move.To].Pirates)
        {
            if (_analysis.EnemyTeamIds.Contains(enemy.TeamId) == false)
            {
                continue;
            }

            if (enemy.Type == PirateType.Friday)
            {
                // Пятница переходит на нашу сторону вместе с тем, что собирался добыть
                gain += ScoreWeights.FridayBonus + ScoreWeights.FridayDenyShare * potential;
                continue;
            }

            // чем дальше противник от своего корабля, тем обиднее
            var enemyShip = _board.Teams[enemy.TeamId].ShipPosition;
            gain += ScoreWeights.AttackBonus +
                    Math.Min(1.0, ScoreWeights.AttackDistanceBonus * Board.Distance(enemy.Position.Position, enemyShip)) +
                    ScoreWeights.EnemyDenyShare * potential;
        }

        return gain;
    }

    /// <summary>
    /// Ход кораблём: монеты нести ближе или дальше, а пловец под килем погибает
    /// </summary>
    private double ShipMoveScore(Move move)
    {
        double score = _analysis.ShipMoveGain(move.To.Position);
        foreach (var pirate in _board.AllPirates)
        {
            if (pirate.Position.Position == move.To.Position &&
                _board.Map[pirate.Position.Position].Type == TileType.Water)
            {
                score += _analysis.EnemyTeamIds.Contains(pirate.TeamId)
                    ? ScoreWeights.ShipCrashBonus
                    : ScoreWeights.ShipCrashPenalty;
            }
        }

        return score;
    }

    /// <summary>
    /// Разлом: второй ход - точная ценность обмена с уже выбранной первой клеткой,
    /// первый ход - лучшая ценность обмена с соседними клетками (вторая выбирается из соседних)
    /// </summary>
    private double QuakeScore(Position cell)
    {
        if (quakeFirstCell != null)
        {
            return _useZoneQuakeModel
                ? SwapGain(quakeFirstCell, cell)
                : LegacySwapHarm(quakeFirstCell, cell);
        }

        double bestGain = 0;
        foreach (var (dx, dy) in QuakeNeighborDeltas)
        {
            int x = cell.X + dx;
            int y = cell.Y + dy;
            if (x < 0 || x >= _board.MapSize || y < 0 || y >= _board.MapSize)
            {
                continue;
            }

            double gain = _useZoneQuakeModel ? SwapGain(cell, new Position(x, y)) : HarmAt(new Position(x, y));
            bestGain = Math.Max(bestGain, gain);
        }

        return bestGain;
    }

    /// <summary>
    /// Старая модель разлома: уносим вредную клетку подальше от наших пиратов и монет
    /// </summary>
    private double LegacySwapHarm(Position first, Position second)
    {
        return HarmAt(first) + HarmAt(second)
               - HarmOf(_board.Map[second.X, second.Y].Type, first)
               - HarmOf(_board.Map[first.X, first.Y].Type, second);
    }

    /// <summary>
    /// Вред клетки для нашей команды: опасный тип рядом с нашими пиратами и монетами
    /// </summary>
    private double HarmAt(Position cell) => HarmOf(_board.Map[cell.X, cell.Y].Type, cell);

    private double HarmOf(TileType type, Position cell)
    {
        double harm = type switch
        {
            TileType.Cannibal => 3,
            TileType.Trap => 2,
            TileType.Hole => 2,
            TileType.RumBarrel => 1,
            TileType.Cannon => 1,
            TileType.Crocodile => 1,
            TileType.Ice => 0.5,
            TileType.Spinning => 0.5,
            TileType.Arrow => 0.2,
            _ => 0
        };
        if (harm == 0)
        {
            return 0;
        }

        int distance = _analysis.OwnPirates.Select(pirate => Board.Distance(pirate.Position.Position, cell)).Min();
        foreach (var coin in _analysis.AvailableCoins())
        {
            distance = Math.Min(distance, Board.Distance(coin.Position, cell));
        }

        return harm / (1 + distance);
    }

    private static readonly (int X, int Y)[] QuakeNeighborDeltas =
        [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)];

    /// <summary>
    /// Ценность обмена двух клеток: клетка с большей полезностью должна попасть
    /// в более свою зону - забрать себе коня или четыре стрелки,
    /// а противнику отгрузить людоеда или ловушку
    /// </summary>
    internal double SwapGain(Position first, Position second)
    {
        double qualityFirst = TileQuality(_board.Map[first]);
        double qualitySecond = TileQuality(_board.Map[second]);
        return (qualitySecond - qualityFirst) * (ZoneGain(first) - ZoneGain(second));
    }

    /// <summary>
    /// Покупка клетки по доктрине: покупаем ТОЛЬКО коня на чужой высадке,
    /// если прыжки коня дают противнику больше трёх монет -
    /// конь ускоряет их добычу, и монету за хоронение такого коня отдать не жалко.
    /// Остальные покупки никогда не делаем
    /// </summary>
    /// <param name="cell">Клетка покупки</param>
    /// <param name="score">Ценность покупки для сравнения с другими ходами</param>
    internal bool TryBuyScore(Position cell, out double score)
    {
        score = double.NegativeInfinity;
        EnsureLandings();

        var tile = _board.Map[cell];

        // только конь и только на чужой высадке
        if (tile.Type != TileType.Horse ||
            tile.Used ||
            _enemyLandings.Contains(cell) == false)
        {
            return false;
        }

        // конь даёт противнику удачную высадку, только если за два хода с прыжков коня
        // доступно больше трёх монет - иначе его хоронение ничего не меняет
        int jumpCoins = JumpCoinsTwoMoves(cell);
        if (jumpCoins <= ScoreWeights.BuyDenyMinJumpCoins)
        {
            return false;
        }

        // доктрина: конь с богатыми прыжками на чужой высадке хороним -
        // ценность растёт с числом монет, которые противник потеряет
        score = 1.0 + 0.5 * (jumpCoins - ScoreWeights.BuyDenyMinJumpCoins);
        return true;
    }

    /// <summary>
    /// Открытые монеты, доступные противнику с коня за два хода:
    /// первый ход - прыжки коня, второй - шаги по соседним клеткам
    /// и прыжки с клеток, где стоит ещё один конь
    /// </summary>
    private int JumpCoinsTwoMoves(Position horseCell)
    {
        var zone = new HashSet<Position> { horseCell };

        // первый ход: клетки прыжков коня
        var firstCells = new List<Position>();
        foreach (var (dx, dy) in HorseJumpDeltas)
        {
            int x = horseCell.X + dx;
            int y = horseCell.Y + dy;
            if (x < 0 || x >= _board.MapSize || y < 0 || y >= _board.MapSize)
            {
                continue;
            }

            var cell = new Position(x, y);
            firstCells.Add(cell);
            zone.Add(cell);
        }

        // второй ход: шаги по соседним клеткам и прыжки с второго коня
        foreach (var cell in firstCells)
        {
            if (_board.Map[cell].Type == TileType.Horse)
            {
                foreach (var (dx, dy) in HorseJumpDeltas)
                {
                    zone.Add(new Position(cell.X + dx, cell.Y + dy));
                }
            }

            foreach (var (dx, dy) in QuakeNeighborDeltas)
            {
                zone.Add(new Position(cell.X + dx, cell.Y + dy));
            }
        }

        int coins = 0;
        foreach (var position in zone)
        {
            if (position.X < 0 || position.X >= _board.MapSize ||
                position.Y < 0 || position.Y >= _board.MapSize)
            {
                continue;
            }

            var tile = _board.Map[position];
            if (tile.Type == TileType.Unknown)
            {
                // закрытые клетки не подглядываем
                continue;
            }

            coins += tile.Levels.Sum(level => level.Coins + level.BigCoins * Constants.BigCoinValue);
        }

        return coins;
    }

    private static readonly (int X, int Y)[] HorseJumpDeltas =
        [(-2, -1), (-2, 1), (-1, -2), (-1, 2), (1, -2), (1, 2), (2, -1), (2, 1)];

    /// <summary>
    /// Сколько клеток от своей высадки ещё считается зоной разведки
    /// </summary>
    private const int ScoutLandingDistance = 2;

    /// <summary>
    /// Бонус разведки у своей высадки: без него высадка на закрытую клетку
    /// соперничает за ходы с перестановками корабля на равных - и корабль ходит туда-сюда.
    /// Вдали от высадки разведка не поощряется - пираты должны собирать монеты
    /// </summary>
    private double ScoutBonusNearOwnLanding(Position cell)
    {
        EnsureLandings();
        return Board.Distance(cell, _ownLanding) <= ScoutLandingDistance ? _scoutOpenBonus : 0;
    }

    private readonly Dictionary<Position, double> _zoneGains = [];
    private Position? _ownLanding;
    private Position? _allyLanding;
    private List<Position>? _enemyLandings;
    private List<Position>? _enemyShips;
    private bool _landingsReady;

    private void EnsureLandings()
    {
        if (_landingsReady)
        {
            return;
        }

        _ownLanding = _board.GetShipLanding(_analysis.Team.ShipPosition);
        _allyLanding = _analysis.Team.AllyTeamId.HasValue
            ? _board.GetShipLanding(_board.Teams[_analysis.Team.AllyTeamId.Value].ShipPosition)
            : null;
        _enemyLandings = _analysis.EnemyTeamIds
            .Select(id => _board.GetShipLanding(_board.Teams[id].ShipPosition))
            .ToList();
        _enemyShips = _analysis.EnemyTeamIds
            .Select(id => _board.Teams[id].ShipPosition)
            .ToList();
        _landingsReady = true;
    }

    /// <summary>
    /// Чья зона высадки у клетки: +1 - своя, -1 - противника, 0 - ничейная земля.
    /// Ближе к своим пиратам зона чуть сильнее своя
    /// </summary>
    private double ZoneGain(Position cell)
    {
        if (_zoneGains.TryGetValue(cell, out double zone))
        {
            return zone;
        }

        EnsureLandings();

        double own = 1.0 / (1 + Board.Distance(cell, _ownLanding));

        // высадка союзника (2x2) - вторая своя зона с половинным весом
        if (_allyLanding != null)
        {
            own += 0.5 / (1 + Board.Distance(cell, _allyLanding));
        }

        double enemy = _enemyLandings.Count > 0
            ? _enemyLandings.Max(landing => 1.0 / (1 + Board.Distance(cell, landing)))
            : 0;

        foreach (var pirate in _analysis.OwnPirates.Where(pirate => pirate.IsActive))
        {
            own += 0.3 / (1 + Board.Distance(cell, pirate.Position.Position));
        }

        foreach (var enemyTeamId in _analysis.EnemyTeamIds)
        {
            foreach (var pirate in _board.Teams[enemyTeamId].Pirates.Where(pirate => pirate.IsActive))
            {
                enemy += 0.3 / (1 + Board.Distance(cell, pirate.Position.Position));
            }
        }

        zone = own - enemy;
        _zoneGains[cell] = zone;
        return zone;
    }

    private readonly Dictionary<Position, double> _tileQualities = [];

    /// <summary>
    /// Полезность клетки тому, кто на неё высадится:
    /// конь даёт мобильность, герои - лишнего пирата,
    /// людоед, ловушка, пещера и трава - беду, шар блокирует саму высадку.
    /// Стрелка ценна выходами на сушу и вредна выходами в воду,
    /// пушка - выстрелом к своему кораблю и вредна выстрелом к кораблю противника.
    /// Монеты не считаются: клетки при разломе меняются без монет, а покупаемая клетка их не содержит
    /// </summary>
    private double TileQuality(Tile tile)
    {
        if (_tileQualities.TryGetValue(tile.Position, out double quality))
        {
            return quality;
        }

        EnsureLandings();

        quality = tile.Type switch
        {
            TileType.Cannibal => -3,
            TileType.Cannabis when tile.Used == false => -2,
            TileType.Trap => -2,
            TileType.Caramba when tile.Used == false => -1.5,
            TileType.Hole => -1.5,
            TileType.Crocodile => -1,
            TileType.RumBarrel => -1,
            TileType.Spinning => -0.5,
            TileType.Quake when tile.Used == false => -0.5,
            TileType.Horse => 2,
            TileType.Balloon when tile.Used == false => -1.5,
            TileType.Airplane when tile.Used == false => 1.5,
            TileType.Lighthouse when tile.Used == false => 1,
            TileType.Friday when tile.Used == false => 1,
            TileType.Missioner when tile.Used == false => 1,
            TileType.BenGunn when tile.Used == false => 1,
            TileType.Arrow => ArrowQuality(tile),
            TileType.Ice => 0.5,
            TileType.Cannon => CannonQuality(tile),
            _ => 0
        };

        _tileQualities[tile.Position] = quality;
        return quality;
    }

    /// <summary>
    /// Стрелка: несёт пирата на клетку выхода.
    /// Выход на сушу - плюс, выход в воду - пират плывёт
    /// </summary>
    private double ArrowQuality(Tile tile)
    {
        double value = 0;
        foreach (var delta in ArrowsCodesHelper.GetExitDeltas(tile.Code))
        {
            int x = tile.Position.X + delta.X;
            int y = tile.Position.Y + delta.Y;
            if (x < 0 || x >= _board.MapSize || y < 0 || y >= _board.MapSize)
            {
                continue;
            }

            value += _board.Map[x, y].Type == TileType.Water ? -0.3 : 0.2;
        }

        return value;
    }

    /// <summary>
    /// Пушка: выстреливает пирата в воду.
    /// Выстрел к своему кораблю - быстрая дорога, к чужому - дарим пирата сопернику
    /// </summary>
    private double CannonQuality(Tile tile)
    {
        var fly = Board.GetCannonFly(tile.Direction, tile.Position, _board.MapSize).Position;
        double distOwn = Board.Distance(fly, _analysis.Team.ShipPosition);
        double distEnemy = _enemyShips.Count > 0
            ? _enemyShips.Min(ship => Board.Distance(fly, ship))
            : distOwn;

        return distEnemy < distOwn ? -1 : 0.5;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Players.Medium;

/// <summary>
/// Оценка хода: что команда получит, если пират его сделает
/// </summary>
/// <param name="analysis">Разбор позиции</param>
/// <param name="quakeFirstCell">Первая клетка разлома, когда выбирается вторая</param>
/// <param name="waterLandingPenalty">Штраф за приводнение в открытую воду, 0 - не учитывать:
/// вплавь пират отрезан от суши, пока не доплывёт до корабля</param>
/// <param name="swimProgressFactor">Цена шага вплавь ближе к своему кораблю, 0 - не учитывать:
/// иначе пират бултыхается на месте - клетки воды одинаково бесполезны</param>
internal sealed class MoveScorer(TurnAnalysis analysis, Position? quakeFirstCell,
    double waterLandingPenalty = 0, double swimProgressFactor = 0)
{
    private readonly TurnAnalysis _analysis = analysis;
    private readonly Board _board = analysis.Board;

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
            // так пират не оставляет за собой одиночных закрытых клеток
            gain += ScoreWeights.ExploreDensityBonus * _analysis.UnknownNeighboursCount(move.To.Position);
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
                gain -= ScoreWeights.QuakePenalty;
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

        // приводнение в открытую воду: пират отрезан от суши,
        // ходить, открывать клетки и добывать монеты он сможет, только доплыв до корабля
        if (waterLandingPenalty > 0 &&
            _analysis.IsOwnShip(landingPosition) == false &&
            board.Map[landingPosition].Type == TileType.Water)
        {
            gain -= waterLandingPenalty;
        }

        // вплавь плыть надо к кораблю: шаг ближе к нему ценнее шага в сторону -
        // иначе пират бултыхается на месте, все клетки воды одинаково бесполезны
        if (swimProgressFactor > 0 &&
            fromTile.Type == TileType.Water &&
            _analysis.IsOwnShip(landingPosition) == false &&
            board.Map[landingPosition].Type == TileType.Water)
        {
            gain += swimProgressFactor *
                    (Board.Distance(move.From.Position, _analysis.OwnShip) -
                     Board.Distance(landingPosition, _analysis.OwnShip));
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
    /// Разлом меняет две клетки местами: вредную клетку уносим подальше от наших пиратов и монет.
    /// Первой выбираем самую вредную, второй - самую безобидную издалека
    /// </summary>
    private double QuakeScore(Position cell)
    {
        if (quakeFirstCell == null)
        {
            return HarmAt(cell);
        }

        // после обмена клетка cell оказывается на месте первой, а её клетка - на месте cell
        return HarmAt(quakeFirstCell) + HarmAt(cell)
               - HarmOf(_board.Map[cell.X, cell.Y].Type, quakeFirstCell)
               - HarmOf(_board.Map[quakeFirstCell.X, quakeFirstCell.Y].Type, cell);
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

        // чем ближе к нашим, тем вредней
        int distance = _analysis.OwnPirates.Select(pirate => Board.Distance(pirate.Position.Position, cell)).Min();
        foreach (var coin in _analysis.AvailableCoins())
        {
            distance = Math.Min(distance, Board.Distance(coin.Position, cell));
        }

        return harm / (1 + distance);
    }
}

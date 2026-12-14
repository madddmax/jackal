using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using System.Text.Json.Serialization;

namespace Jackal.Core;

public class Board
{
    [JsonIgnore]
    public readonly IMapGenerator Generator;
        
    /// <summary>
    /// Размер стороны карты с учетом воды
    /// </summary>
    public readonly int MapSize;
        
    public readonly Map Map;

    public Team[] Teams;

    [JsonIgnore]
    public List<Pirate> AllPirates
    {
        get
        {
            var allPirates = new List<Pirate>();
            foreach (var teamPirates in Teams.Select(item => item.Pirates.ToList<Pirate>()))
            {
                allPirates.AddRange(teamPirates);
            }

            return allPirates;
        }
    }
        
    [JsonIgnore]
    public List<Pirate>? DeadPirates { get; set; }

    public IEnumerable<Tile> AllTiles(Predicate<Tile> selector)
    {
        for (int i = 0; i < MapSize; i++)
        {
            for (int j = 0; j < MapSize; j++)
            {
                var tile = Map[i, j];
                if (selector(tile))
                    yield return tile;
            }
        }
    }

    [JsonConstructor]
    public Board(int mapSize, Map map, Team[] teams)
    {
        MapSize = mapSize;
        Map = map;
        Teams = teams;
    }

    public Board(GameRequest request)
    {
        Generator = request.MapGenerator;
        MapSize = request.MapSize;
        Teams = TeamsFactory.Create(request);
        Map = MapFactory.Create(MapSize, Teams);
    }

    /// <summary>
    /// Возвращаем список всех полей, в которые можно попасть из исходного поля
    /// </summary>
    public List<AvailableMove> GetAllAvailableMoves(
        AvailableMovesTask task, 
        TilePosition source, 
        TilePosition prev, 
        SubTurnState subTurn,
        Position[] allyShips)
    {
        var sourceTile = Map[source.Position];

        var ourTeamId = task.TeamId;
        var ourTeam = Teams[ourTeamId];
        var isFriday = task.PirateType == PirateType.Friday;
        var isMissioner = task.PirateType == PirateType.Missioner && task.PirateIsFallen == false;

        // через проходную клетку (стрелку, коня, льда, крокодила) ходим рекурсивно:
        // такой ход не считается атакой сразу с клетки отправления
        bool viaPassThrough = source != task.Source;

        // вынужденное продолжение хода сразу после открытия стрелки или льда:
        // они уносят пирата на соседнюю клетку без выбора
        bool forcedContinuation = subTurn.TileJustOpened &&
                                  !subTurn.AirplaneFlying &&
                                  sourceTile.Type is TileType.Arrow or TileType.Ice;

        // конь открыт только что: прыжки с него в воду и на чужой корабль -
        // вынужденные ходы, они доступны, только если нет безопасного прыжка (см. конец метода)
        bool horseJustOpened = source == task.Source &&
                               sourceTile.Type == TileType.Horse &&
                               subTurn.TileJustOpened;

        if (sourceTile.Type is TileType.Arrow or TileType.Horse or TileType.Ice or TileType.Crocodile)
        {
            var prevMoveDelta = sourceTile.Type == TileType.Ice
                ? Position.GetDelta(prev.Position, source.Position)
                : null;

            // запоминаем, что в текущую клетку уже не надо возвращаться
            task.AlreadyCheckedList.Add(new CheckedPosition(source, prevMoveDelta));
        }

        var goodTargets = new List<AvailableMove>();
            
        // доступно воскрешение - нового пирата на деревне может выставить только обычный пират
        if (task.PirateType == PirateType.Usual &&
            sourceTile.Type == TileType.RespawnFort &&
            sourceTile.Pirates.Any(p => p.Type == PirateType.Usual) &&
            ourTeam.Pirates.Count(p => p.Type == PirateType.Usual) < 3)
        {
            var respawnMove = AvailableMoveFactory.RespawnMove(task.Source, source);
            goodTargets.Add(respawnMove);
            task.AlreadyCheckedList.Add(new CheckedPosition(source));
        }
        
        // места всех возможных ходов
        IEnumerable<TilePosition> positionsForCheck = GetAllTargetsForSubTurn(
            source, prev, ourTeam, subTurn, allyShips, isFriday
        );

        foreach (var newPosition in positionsForCheck)
        {
            if (task.AlreadyCheckedList.Count > 0)
            {
                var incomeDelta = Position.GetDelta(source.Position, newPosition.Position);
                var currentCheck = new CheckedPosition(newPosition, incomeDelta);

                if (WasCheckedBefore(task.AlreadyCheckedList, currentCheck))
                {
                    // попали по рекурсии в ранее просмотренную клетку
                    continue;
                }
            }
            
            if (subTurn.QuakePhase > 0)
            {
                // разыгрываем ход разлома
                var quakeMove = AvailableMoveFactory.QuakeMove(task.Source, newPosition, prev, subTurn.QuakePhase);
                goodTargets.Add(quakeMove);
                continue;
            }

            // герой остается на клетке самолета, отказываясь от полета
            if (newPosition == source && source == task.Source && sourceTile.Type == TileType.Airplane)
            {
                goodTargets.Add(AvailableMoveFactory.AirplaneStayMove(task.Source));
                continue;
            }
            
            // сдвиг своего или союзного корабля - только прямой ход с корабля,
            // нырок в воду по стрелке с корабля корабль не двигает
            bool isShipMoving = source == task.Source && IsShipMove(ourTeam, task.Source, newPosition);

            var usualMove = AvailableMoveFactory.UsualMove(task.Source, newPosition, source, isShipMoving, viaPassThrough);
            var coinMove = AvailableMoveFactory.CoinMove(task.Source, newPosition, source, viaPassThrough);
            var bigCoinMove = AvailableMoveFactory.BigCoinMove(task.Source, newPosition, source, viaPassThrough);
            
            // проверяем, что на этой клетке
            var newPositionTile = Map[newPosition.Position];

            // пушка выстреливает героя в клетку воды - запреты героя и запреты атаки для неё проверяем на клетке приводнения
            var landingPosition = GetLandingPosition(newPosition);

            // стрелка или лёд, только что открытые, могут занести Пятницу на клетку с ромом:
            // такого хода он не выбирает, но если другого продолжения нет, его заносит туда
            bool fridayForcedOntoRum = isFriday && forcedContinuation &&
                                       IsRumTile(newPositionTile);

            // Пятница не атакует, не ходит за ромом и не управляет кораблём,
            // а на чужой корабль может шагнуть и погибнуть
            if (isFriday && !fridayForcedOntoRum &&
                (!CanFridayEnter(ourTeam, Map[landingPosition.Position], Map[landingPosition]) ||
                 isShipMoving))
                continue;

            // этот ход игроку не показываем: если другого продолжения хода нет,
            // Пятницу заносит на ром - там он выпивает бутылку и гибнет (см. MovingAction)
            if (fridayForcedOntoRum)
            {
                task.ForcedFridayRumMoves.Add(usualMove);
                continue;
            }

            // стрелка или лёд, только что открытые, могут занести миссионера на клетку с ромом -
            // тогда ром достаётся ему случайно; с только что открытого коня на ром он тоже может только упасть
            bool missionerForcedOntoRum = isMissioner && (forcedContinuation || horseJustOpened) &&
                                          IsRumTile(newPositionTile);

            // миссионер в обычном состоянии не атакует, не ходит за ромом
            // и не выбирает ход на чужой корабль
            if (isMissioner &&
                (IsEnemyShipPosition(ourTeam, newPosition.Position) ||
                 (!missionerForcedOntoRum &&
                  !CanMissionerEnter(newPositionTile, Map[newPosition], ourTeam.EnemyTeamIds))))
                continue;

            // миссионер в обычном состоянии не выбирает ход на пушку, которая перенесёт его на соперника,
            // и на клетку с ромом, даже если его туда заносит только что открытая стрелка или лёд
            // или он сам стоит на только что открытом коне:
            // ходы откладываем, они доступны только если другого хода нет
            if (isMissioner &&
                (missionerForcedOntoRum ||
                 (newPositionTile.Type == TileType.Cannon &&
                  !CanMissionerEnterByCannon(ourTeam, newPositionTile))))
            {
                task.ForcedMissionerMoves.Add(usualMove);
                continue;
            }

            var newPositionTileLevel = Map[newPosition];

            // единственная открытая пещера на карте -
            // герои разных команд могут находиться в ней, не атакуя друг друга
            bool singleHoleTarget = IsSingleOpenHole(newPosition.Position);

            bool attackBlocked = IsAttackBlocked(ourTeam, landingPosition, source, viaPassThrough, isFriday, isMissioner);

            switch (newPositionTile.Type)
            {
                case TileType.Unknown:
                    usualMove.Prev = !subTurn.AirplaneFlying ? source.Position : null;
                    usualMove.MoveType = subTurn.LighthouseViewCount > 0
                        ? MoveType.WithLighthouse
                        : MoveType.Usual;
                    
                    goodTargets.Add(usualMove);
                    break;

                case TileType.Water:
                    if (allyShips.Contains(newPosition.Position))
                    {
                        // заходим на свой корабль
                        if (!attackBlocked)
                            goodTargets.Add(usualMove);

                        if (!isMissioner && Map[task.Source].Coins > 0)
                            goodTargets.Add(coinMove);

                        if (!isMissioner && Map[task.Source].BigCoins > 0)
                            goodTargets.Add(bigCoinMove);
                    }
                    else if (sourceTile.Type == TileType.Water)
                    {
                        // пират плавает на корабле или брасом
                        if (!attackBlocked)
                            goodTargets.Add(usualMove);
                    }
                    else if ((sourceTile.Type is TileType.Arrow or TileType.Cannon) || horseJustOpened)
                    {
                        // ныряем с земли в воду по стрелке или пушке,
                        // с только что открытого коня нырок - вынужденный ход, он откладывается до конца генерации;
                        // обычного миссионера в воде атаковать нельзя - с монетой тоже
                        if (!attackBlocked)
                        {
                            goodTargets.Add(usualMove);

                            if (!isMissioner && Map[task.Source].Coins > 0)
                                goodTargets.Add(coinMove);

                            if (!isMissioner && Map[task.Source].BigCoins > 0)
                                goodTargets.Add(bigCoinMove);
                        }
                    }
                    else if (sourceTile.Type == TileType.Ice && subTurn.TileJustOpened)
                    {
                        // принудительный нырок со льда в воду - возможен только если
                        // после открытия новой клетки нет другого доступного хода,
                        // поэтому откладываем ходы и добавляем их в конце генерации
                        if (!attackBlocked)
                            task.ForcedWaterDives.Add(usualMove);

                        if (!isMissioner && Map[task.Source].Coins > 0)
                            task.ForcedWaterDives.Add(coinMove);

                        if (!isMissioner && Map[task.Source].BigCoins > 0)
                            task.ForcedWaterDives.Add(bigCoinMove);
                    }

                    break;

                case TileType.Fort:
                case TileType.RespawnFort:
                    if (newPositionTile.HasNoEnemy(ourTeam.EnemyTeamIds))
                    {
                        // форт не занят противником
                        goodTargets.Add(usualMove);
                    }
                    break;
                    
                // перелет с неиспользованного самолета на открытый лёд: по правилам полет продолжается,
                // с клетки льда можно улететь куда угодно; все клетки острова доступны и прямым перелетом,
                // поэтому добавляем только возврат на клетку самолета - самолет израсходован, а пират остался на месте
                case TileType.Ice when source == task.Source &&
                                     sourceTile is { Type: TileType.Airplane, Used: false }:
                    goodTargets.Add(
                        AvailableMoveFactory.UsualMove(task.Source, task.Source, source, viaPassThrough: true)
                    );
                    break;

                case TileType.Ice:
                case TileType.Horse:
                case TileType.Arrow:
                case TileType.Crocodile:
                    goodTargets.AddRange(
                        GetAllAvailableMoves(
                            task,
                            newPosition,
                            source,
                            subTurn,
                            allyShips
                        )
                    );
                    break;
                    
                case TileType.Jungle:
                    goodTargets.Add(usualMove);
                    break;

                case TileType.Hole when singleHoleTarget:
                    // в единственной открытой пещере могут находиться герои разных команд,
                    // монету в неё можно принести даже к сопернику
                    goodTargets.Add(usualMove);

                    if (!isMissioner && Map[task.Source].Coins > 0)
                        goodTargets.Add(coinMove);

                    if (!isMissioner && Map[task.Source].BigCoins > 0)
                        goodTargets.Add(bigCoinMove);
                    break;
                
                case TileType.Cannon:
                    // пушка выстреливает героя в воду - атаку он наносит в клетке приводнения,
                    // запреты атаки проверены на ней: обычного миссионера в воде атаковать нельзя - с монетой тоже
                    if (!attackBlocked)
                    {
                        goodTargets.Add(usualMove);

                        if (!isMissioner && Map[task.Source].Coins > 0)
                            goodTargets.Add(coinMove);

                        if (!isMissioner && Map[task.Source].BigCoins > 0)
                            goodTargets.Add(bigCoinMove);
                    }
                    break;

                default:
                    if (!attackBlocked)
                        goodTargets.Add(usualMove);

                    if (!isMissioner &&
                        Map[task.Source].Coins > 0 &&
                        newPositionTileLevel.HasNoEnemy(ourTeam.EnemyTeamIds))
                    {
                        goodTargets.Add(coinMove);
                    }

                    if (!isMissioner &&
                        Map[task.Source].BigCoins > 0 &&
                        newPositionTileLevel.HasNoEnemy(ourTeam.EnemyTeamIds))
                    {
                        goodTargets.Add(bigCoinMove);
                    }
                    break;
            }
        }

        if (source == task.Source)
        {
            // с только что открытого коня любой ход в воду - прыжком или по открытой стрелке со следующей клетки -
            // вынужденный нырок: он доступен, только если нет безопасного прыжка на землю или на свой корабль
            if (horseJustOpened)
            {
                List<AvailableMove> waterLandings = goodTargets
                    .Where(x => Map[x.To.Position].Type == TileType.Water && !allyShips.Contains(x.To.Position))
                    .ToList();
                goodTargets.RemoveAll(waterLandings.Contains);
                task.ForcedWaterDives.InsertRange(0, waterLandings);
            }

            // другого доступного хода нет - разрешаем отложенные ходы:
            // принудительный нырок со льда или с коня в воду
            // и вынужденный ход миссионера на пушку или на клетку с ромом
            if (goodTargets.Count == 0)
            {
                goodTargets.AddRange(task.ForcedWaterDives);

                // с только что открытого коня миссионер попадает на ром, только если нырнуть некуда
                if (goodTargets.Count == 0 || horseJustOpened == false)
                {
                    goodTargets.AddRange(task.ForcedMissionerMoves);
                }
            }
        }

        return goodTargets;
    }

    /// <summary>
    /// Возвращаем все позиции, в которые в принципе достижимы из заданной клетки за один подход
    /// (не проверяется, допустим ли такой ход)
    /// </summary>
    private List<TilePosition> GetAllTargetsForSubTurn(
        TilePosition source,
        TilePosition prev,
        Team ourTeam,
        SubTurnState subTurn,
        Position[] allyShips,
        bool isFriday)
    {
        var rez = GetNearDeltas(source.Position)
            .Where(IsValidMapPosition)
            .Where(x =>
                Map[x].Type != TileType.Water ||
                allyShips.Contains(x)
            )
            .Select(IncomeTilePosition);
            
        var sourceTile = Map[source.Position];
        switch (sourceTile.Type)
        {
            case TileType.Hole:
                var holeTiles = AllTiles(x => x.Type == TileType.Hole).ToList();
                if (holeTiles.Count == 1)
                {
                    rez = new List<TilePosition>();
                }
                else if (subTurn.FallingInTheHole)
                {
                    var freeHoleTiles = holeTiles
                        .Where(x => x.Position != source.Position && x.HasNoEnemy(ourTeam.EnemyTeamIds))
                        .ToList();

                    if (freeHoleTiles.Count > 0)
                    {
                        rez = freeHoleTiles.Select(x => IncomeTilePosition(x.Position));
                    }
                }
                break;
            case TileType.Horse:
                // какие прыжки в воду доступны, решает GetAllAvailableMoves:
                // на корабль - всегда, нырок - только с только что открытого коня
                rez = GetHorseDeltas(source.Position)
                    .Where(IsValidMapPosition)
                    .Select(IncomeTilePosition);
                break;
            case TileType.Arrow:
                rez = GetArrowsDeltas(sourceTile.Code, source.Position)
                    .Select(IncomeTilePosition);
                break;
            case TileType.Airplane:
                // неиспользованный самолет уносит на любую клетку острова,
                // герой, только что зашедший на самолет, может остаться на клетке
                if (sourceTile.Used == false)
                {
                    rez = GetAirplaneMoves()
                        .Where(x => x.Position != source.Position);

                    if (subTurn.AirplaneEntered)
                        rez = rez.Append(IncomeTilePosition(source.Position));
                }
                break;
            case TileType.Crocodile:
                // крокодил возвращает пирата на клетку, с которой тот пришел, -
                // при перелете на самолете это ход на ту же клетку
                rez = new[] { IncomeTilePosition(prev.Position) };
                break;
            case TileType.Ice:
                if (subTurn.AirplaneFlying)
                {
                    // самолетом открыли лёд - полет продолжается с клетки льда
                    rez = GetAirplaneMoves()
                        .Where(x => x.Position != source.Position);
                    break;
                }
                
                var prevDelta = Position.GetDelta(prev.Position, source.Position);
                var target = Position.AddDelta(source.Position, prevDelta);
                rez = new[] { IncomeTilePosition(target) };
                break;
            case TileType.Spinning:
                if (source.Level > 0 && !subTurn.DrinkRumBottle)
                {
                    // обычный герой без бутылки рома может только спуститься на уровень ниже,
                    // Пятница выходит с задерживающей клетки сам: на уровень ниже или сразу на соседнюю клетку
                    var stepDown = new TilePosition(source.Position, source.Level - 1);
                    rez = isFriday ? rez.Append(stepDown) : [stepDown];
                }
                break;
            case TileType.Water:
                if (allyShips.Contains(source.Position))
                {
                    // со своего корабля, Пятница кораблём не управляет - ему доступна только высадка,
                    // кораблём нельзя задеть миссионера в обычном состоянии
                    IEnumerable<Position> shipTargets = isFriday
                        ? new[] { GetShipLanding(source.Position) }
                        : GetPossibleShipMoves(source.Position, MapSize)
                            .Where(x => HasEnemyNormalMissioner(x, ourTeam.EnemyTeamIds) == false)
                            .Append(GetShipLanding(source.Position));
                    rez = shipTargets.Select(IncomeTilePosition);
                }
                else
                {
                    // пират плавает в воде
                    rez = GetPossibleSwimming(source.Position)
                        .Select(IncomeTilePosition);
                }
                break;
        }

        if (subTurn.LighthouseViewCount > 0)
        {
            // просмотр карты с маяка
            rez = AllTiles(x => x.Type == TileType.Unknown)
                .Select(x => IncomeTilePosition(x.Position));
        }

        if (subTurn.QuakePhase > 0)
        {
            // перемещение клеток землетрясением
            rez = AllTiles(x =>
                    x.HasCoinsOnAnyLevel == false &&
                    x.Type != TileType.Water &&
                    !x.Levels.SelectMany(l => l.Pirates).Any() &&
                    (x.Position != prev.Position || subTurn.QuakePhase == 2)
                )
                .Select(x => IncomeTilePosition(x.Position));
        }
            
        return rez.Where(x => IsValidMapPosition(x.Position)).ToList();
    }

    /// <summary>
    /// Единственная открытая пещера на карте -
    /// герои разных команд могут находиться в ней, не атакуя друг друга
    /// </summary>
    public bool IsSingleOpenHole(Position position) =>
        Map[position].Type == TileType.Hole &&
        AllTiles(x => x.Type == TileType.Hole).Count() == 1;

    /// <summary>
    /// Запрещена ли атака при заходе героя на клетку target -
    /// общая проверка для списка ходов и для CanMakeMove, чтобы они не расходились:
    /// обычного миссионера нельзя атаковать никому, кроме Пятницы,
    /// а с клетки, где стоит миссионер в обычном состоянии, нельзя атаковать сразу никому, кроме самого миссионера
    /// (для клетки-вертушки это относится только к тому же уровню, где стоит миссионер).
    /// Ход через проходную клетку (стрелку, коня, льда, крокодила) - не атака сразу,
    /// в единственной открытой пещере герои разных команд не атакуют друг друга.
    /// Для шага на пушку клетка цели - клетка приводнения, куда пушка выстреливает героя
    /// </summary>
    private bool IsAttackBlocked(
        Team ourTeam, TilePosition target, TilePosition source, bool viaPassThrough, bool isFriday, bool isMissioner)
    {
        if (IsSingleOpenHole(target.Position))
            return false;

        var targetLevel = Map[target];

        // враги на клетке-цели
        bool targetHasEnemy = !targetLevel.HasNoEnemy(ourTeam.EnemyTeamIds);
        bool targetHasEnemyMissioner = targetLevel.Pirates
            .Any(p => p is { Type: PirateType.Missioner, IsFallen: false } &&
                      ourTeam.EnemyTeamIds.Contains(p.TeamId));

        // миссионер в обычном состоянии гасит атаки со своей клетки
        bool pacifiedSource = viaPassThrough == false &&
                              Map[source.Position].Type is not (TileType.Arrow or TileType.Horse or TileType.Ice or TileType.Crocodile) &&
                              Map[source].Pirates.Any(p => p is { Type: PirateType.Missioner, IsFallen: false });

        return (targetHasEnemyMissioner && isFriday == false) ||
               (pacifiedSource && targetHasEnemy && isMissioner == false);
    }

    /// <summary>
    /// Можно ли купить открытую пещеру за монету:
    /// если открытых пещер на карте ровно две - только когда обе пустые
    /// (на них нет монет и героев), иначе оставшаяся после покупки станет единственной открытой пещерой
    /// </summary>
    public bool CanBuyHole(Position position)
    {
        if (Map[position].Type != TileType.Hole)
            return true;

        List<Tile> openHoles = AllTiles(x => x.Type == TileType.Hole).ToList();
        return openHoles.Count != 2 ||
               openHoles.All(x => x.Coins == 0 && x.BigCoins == 0 && x.Levels.SelectMany(l => l.Pirates).Any() == false);
    }

    /// <summary>
    /// Клетка с ромом: бочка или ещё не разобранные бутылки -
    /// за ромом герои не ходят, а случайно попав, миссионер спивается, Пятница гибнет
    /// </summary>
    private static bool IsRumTile(Tile tile) =>
        tile.Type == TileType.RumBarrel ||
        tile is { Type: TileType.RumBottle, Used: false };

    /// <summary>
    /// Может ли Пятница зайти на клетку:
    /// не атакует чужих пиратов (кроме миссионера) и не ходит за ромом
    /// (для пушки проверяется клетка приводнения, куда она выстреливает героя),
    /// в единственную открытую пещеру и в джунгли может зайти даже к врагам;
    /// на чужой корабль может шагнуть и погибнуть, даже если на нём стоят чужие пираты;
    /// на клетку с ромом, куда его заносит только что открытая стрелка или лёд,
    /// Пятница попадает без выбора, когда другого продолжения хода нет (см. GetAllAvailableMoves)
    /// </summary>
    private bool CanFridayEnter(Team ourTeam, Tile tile, TileLevel level) =>
        IsEnemyShipPosition(ourTeam, tile.Position) ||
        IsSingleOpenHole(tile.Position) ||
        tile.Type == TileType.Jungle ||
        (!IsRumTile(tile) &&
         (level.HasNoEnemy(ourTeam.EnemyTeamIds) ||
          level.Pirates.Any(p => p is { Type: PirateType.Missioner, IsFallen: false })));

    /// <summary>
    /// Может ли миссионер в обычном состоянии зайти на клетку:
    /// не атакует чужих пиратов (кроме Пятницы) и не ходит за ромом
    /// (клетка с ромом, на которую его заносит только что открытая стрелка или лёд
    /// и на которую он попадает с только что открытого коня, -
    /// не его выбор, такой ход откладывается, см. GetAllAvailableMoves),
    /// в единственную открытую пещеру и в джунгли может зайти даже к врагам
    /// </summary>
    private bool CanMissionerEnter(Tile tile, TileLevel level, int[] enemyTeamIds) =>
        IsSingleOpenHole(tile.Position) ||
        tile.Type == TileType.Jungle ||
        (!IsRumTile(tile) &&
         (level.HasNoEnemy(enemyTeamIds) ||
          level.Pirates.Any(p => p.Type == PirateType.Friday)));

    /// <summary>
    /// Может ли миссионер в обычном состоянии зайти на пушку:
    /// в клетке воды, куда пушка переносит героя, не должно быть чужих пиратов (кроме Пятницы)
    /// </summary>
    private bool CanMissionerEnterByCannon(Team ourTeam, Tile cannonTile)
    {
        var landing = GetCannonFly(cannonTile.Direction, cannonTile.Position, MapSize);
        return CanMissionerEnter(Map[landing.Position], Map[landing], ourTeam.EnemyTeamIds);
    }

    /// <summary>
    /// Стоит ли на клетке живой миссионер в обычном состоянии из вражеской команды
    /// </summary>
    private bool HasEnemyNormalMissioner(Position position, int[] enemyTeamIds) =>
        Map[position].Pirates.Any(p => p is { Type: PirateType.Missioner, IsFallen: false } &&
                                        enemyTeamIds.Contains(p.TeamId));

    /// <summary>
    /// Является ли клетка чужим кораблем
    /// </summary>
    private bool IsEnemyShipPosition(Team ourTeam, Position position) =>
        ourTeam.EnemyTeamIds.Any(id => Teams[id].ShipPosition == position);

    /// <summary>
    /// Ход является сдвигом своего или союзного корабля
    /// </summary>
    public bool IsShipMove(Team ourTeam, TilePosition from, TilePosition to)
    {
        return IsShipMove(ourTeam.ShipPosition, from, to) ||
               (ourTeam.AllyTeamId.HasValue &&
                IsShipMove(Teams[ourTeam.AllyTeamId.Value].ShipPosition, from, to));
    }

    private bool IsShipMove(Position shipPosition, TilePosition from, TilePosition to) =>
        from.Position == shipPosition &&
        Map[to.Position].Type == TileType.Water &&
        GetPossibleShipMoves(shipPosition, MapSize).Contains(to.Position);

    /// <summary>
    /// Заканчивается ли шаг героя на клетку сразу его гибелью:
    /// шаг не-Пятницы на людоеда, шаг на чужой корабль,
    /// встреча Пятницы с миссионером в обычном состоянии на одном уровне клетки
    /// (в том числе на вертушке, на корабле и в воде) - тогда гибнут все Пятницы и миссионеры,
    /// кроме единственной открытой пещеры, где герои не атакуют друг друга;
    /// Пятница и обычный миссионер не умеют атаковать - с врагами на клетке, кроме джунглей, они гибнут;
    /// пушка выстреливает героя в воду - гибель проверяется на клетке приводнения.
    /// Признак нужен для подсказки игроку и повторяет до хода проверки MovingAction и CheckMissionerAndFriday
    /// </summary>
    public bool IsDeathMove(Team ourTeam, Pirate pirate, TilePosition to)
    {
        // пушка выстреливает героя в воду - гибель ждёт на клетке приводнения
        to = GetLandingPosition(to);

        // на чужом корабле герой гибнет
        if (IsEnemyShipPosition(ourTeam, to.Position))
            return true;

        // в единственной открытой пещере герои не атакуют друг друга
        if (IsSingleOpenHole(to.Position))
            return false;

        var targetLevel = Map[to];
        bool missionerHere = targetLevel.Pirates.Any(p => p is { Type: PirateType.Missioner, IsFallen: false });
        bool fridayHere = targetLevel.Pirates.Any(p => p.Type == PirateType.Friday);

        // встреча Пятницы и миссионера в обычном состоянии гибельна для обоих - в любой команде
        if ((pirate.Type == PirateType.Friday && missionerHere) ||
            (pirate is { Type: PirateType.Missioner, IsFallen: false } && fridayHere))
            return true;

        // людоед съедает всех, кроме Пятницы
        if (Map[to.Position].Type == TileType.Cannibal)
            return pirate.Type != PirateType.Friday;

        // обычного миссионера нельзя атаковать - напавший погибает;
        // Пятница и обычный миссионер не умеют атаковать - с врагами они гибнут; в джунглях драки нет
        bool hasEnemy = targetLevel.Pirates.Any(p => ourTeam.EnemyTeamIds.Contains(p.TeamId));
        return hasEnemy && Map[to.Position].Type != TileType.Jungle &&
               (missionerHere || pirate.Type == PirateType.Friday ||
                pirate is { Type: PirateType.Missioner, IsFallen: false });
    }

    /// <summary>
    /// Пираты команды, которыми можно сделать ход
    /// </summary>
    public List<Pirate> GetMoveActors(int teamId, Move move)
    {
        var pirates = Teams[teamId].Pirates
            .Where(pirate => CanMakeMove(pirate, move))
            .ToList();
        if (pirates.Count > 0)
            return pirates;

        // список ходов и проверки всегда согласованы, но если это не так,
        // ход делает любой пират в клетке - лишь бы игра не остановилась
        return Teams[teamId].Pirates
            .Where(pirate => !pirate.IsDrunk && !pirate.IsInHole && pirate.Position == move.From)
            .ToList();
    }

    /// <summary>
    /// Может ли герой потратить бутылку с ромом на Пятнице или миссионере:
    /// любой герой команды, кроме самого Пятницы и миссионера в обычном состоянии, -
    /// в том числе стоящий в ловушке и пьяный,
    /// но не застрявший в пещере
    /// </summary>
    public static bool CanSpendRumOnHero(Pirate pirate) =>
        pirate.IsInHole == false &&
        pirate.Type != PirateType.Friday &&
        pirate is not { Type: PirateType.Missioner, IsFallen: false };

    /// <summary>
    /// Может ли пират выполнить ход
    /// </summary>
    public bool CanMakeMove(Pirate pirate, Move move)
    {
        // пьяный герой не ходит, но бутылку на Пятнице или миссионере потратить может
        bool isRumOnHero = move.WithRumOnFriday || move.WithRumOnMissioner;

        if ((pirate.IsDrunk && !isRumOnHero) || pirate.IsInHole || pirate.Position != move.From)
            return false;

        // нового пирата на деревне может выставить только обычный пират
        if (move.WithRespawn && pirate.Type != PirateType.Usual)
            return false;

        // бутылку на Пятницу или миссионера может потратить любой герой команды,
        // кроме самого Пятницы и миссионера в обычном состоянии
        if (isRumOnHero)
            return CanSpendRumOnHero(pirate);

        // клетку за монету покупает любой пират команды, сама покупка его не перемещает
        if (move.WithBuyTile)
            return true;

        bool isFriday = pirate.Type == PirateType.Friday;

        // за бутылку с ромом Пятница не платит - он уходит и так бесплатно
        if (isFriday && move.WithRumBottle)
            return false;

        // миссионер в обычном состоянии за бутылку в одиночку не уходит
        if (pirate is { Type: PirateType.Missioner, IsFallen: false } && move.WithRumBottle)
            return false;

        // обычный пират из ловушки и с задерживающей клетки уходит только за бутылку
        bool isStepDown = move.To.Position == move.From.Position &&
                          move.To.Level == move.From.Level - 1;
        if (!isFriday &&
            (pirate.IsInTrap || pirate.Position.Level > 0) &&
            !move.WithRumBottle &&
            !isStepDown)
            return false;

        var ourTeam = Teams[pirate.TeamId];

        // клетки для разлома и воскрешение нового пирата выбираются на расстоянии -
        // на клетке цели герой не оказывается
        if (move.WithQuakeFirst || move.WithQuakeLast || move.WithRespawn)
            return true;

        bool isMissioner = pirate is { Type: PirateType.Missioner, IsFallen: false };

        // ход с монетой сгенерирован для другого пирата на той же клетке:
        // миссионер в обычном состоянии монеты не переносит
        if (isMissioner && (move.WithCoin || move.WithBigCoin))
            return false;

        // может ли герой зайти на клетку цели: Пятница не управляет кораблём, не атакует и не ходит за ромом,
        // миссионер в обычном состоянии не атакует, не ходит за ромом, не выбирает ход на чужой корабль
        // и на пушку, которая перенесёт его на соперника
        // (вынужденный ход на такую пушку или на клетку с ромом, когда других ходов нет,
        // делает любой пират в клетке)
        var targetTile = Map[move.To.Position];

        // пушка выстреливает героя в клетку воды - запреты Пятницы и запреты атаки проверяем на клетке приводнения
        var landingPosition = GetLandingPosition(move.To);

        bool canEnter = isMissioner
            ? IsEnemyShipPosition(ourTeam, move.To.Position) == false &&
              CanMissionerEnter(targetTile, Map[move.To], ourTeam.EnemyTeamIds) &&
              (targetTile.Type != TileType.Cannon || CanMissionerEnterByCannon(ourTeam, targetTile))
            : isFriday
                ? move.IsShipMoving == false &&
                  CanFridayEnter(ourTeam, Map[landingPosition.Position], Map[landingPosition])
                : true;

        switch (targetTile.Type)
        {
            // на закрытой клетке врагов нет, а в джунглях герои не атакуют друг друга
            case TileType.Unknown:
            case TileType.Jungle:
                return canEnter;

            // форт не занят противником
            case TileType.Fort:
            case TileType.RespawnFort:
                return canEnter && targetTile.HasNoEnemy(ourTeam.EnemyTeamIds);

            // остальные клетки: обычного миссионера нельзя атаковать, кроме Пятницы,
            // а с клетки, где стоит обычный миссионер, нельзя атаковать сразу, кроме самого миссионера
            default:
                return canEnter &&
                       IsAttackBlocked(ourTeam, landingPosition, move.From, move.ViaPassThrough, isFriday, isMissioner) == false;
        }
    }

    public void ShowUnknownTiles()
    {
        var unknownTiles = AllTiles(x => x.Type == TileType.Unknown);
        foreach (var tile in unknownTiles)
        {
            OpenTile(tile.Position);
        }
    }

    public Tile OpenTile(Position position)
    {
        var tile = Generator.GetNext(position);
        Map[position] = tile;

        return tile;
    }

    /// <summary>
    /// Перелет на самолете - любая клетка острова, открытая или закрытая;
    /// в воду и на корабли самолет не летает - туда можно попасть только по стрелке или через коня
    /// </summary>
    private IEnumerable<TilePosition> GetAirplaneMoves() =>
        AllTiles(x => x.Type != TileType.Water)
            .Select(x => IncomeTilePosition(x.Position));

    private TilePosition IncomeTilePosition(Position pos)
    {
        return IsValidMapPosition(pos) && Map[pos].Type == TileType.Spinning
            ? new TilePosition(pos, Map[pos].SpinningCount - 1)
            : new TilePosition(pos);
    }

    private static IEnumerable<Position> GetHorseDeltas(Position pos)
    {
        for (int x = -2; x <= 2; x++)
        {
            if (x == 0) continue;
            int deltaY = (Math.Abs(x) == 2) ? 1 : 2;
            yield return new Position(pos.X + x, pos.Y - deltaY);
            yield return new Position(pos.X + x, pos.Y + deltaY);
        }
    }

    private static IEnumerable<Position> GetNearDeltas(Position pos)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                if (x == 0 && y == 0) continue;
                yield return new Position(pos.X + x, pos.Y + y);
            }
        }
    }

    private bool IsValidMapPosition(Position pos)
    {
        return (
            pos.X >= 0 && pos.X < MapSize
                       && pos.Y >= 0 && pos.Y < MapSize //попадаем в карту
                       && Utils.InCorners(pos, 0, MapSize - 1) == false //не попадаем в углы карты
        );
    }

    public static IEnumerable<Position> GetPossibleShipMoves(Position shipPosition, int mapSize)
    {
        if (shipPosition.X == 0 || shipPosition.X == mapSize - 1)
        {
            if (shipPosition.Y > 2)
                yield return new Position(shipPosition.X, shipPosition.Y - 1);
            if (shipPosition.Y < mapSize - 3)
                yield return new Position(shipPosition.X, shipPosition.Y + 1);
        }
        else if (shipPosition.Y == 0 || shipPosition.Y == mapSize - 1)
        {
            if (shipPosition.X > 2)
                yield return new Position(shipPosition.X - 1, shipPosition.Y);
            if (shipPosition.X < mapSize - 3)
                yield return new Position(shipPosition.X + 1, shipPosition.Y);
        }
        else
        {
            throw new Exception("Wrong ship position");
        }
    }

    /// <summary>
    /// Клетка воды, в которую попадает герой, зашедший на пушку
    /// </summary>
    public static TilePosition GetCannonFly(DirectionType direction, Position pos, int mapSize) =>
        direction switch
        {
            DirectionType.Up => new TilePosition(pos.X, (pos.X == 1 || pos.X == mapSize - 2) ? mapSize - 2 : mapSize - 1),
            DirectionType.Right => new TilePosition((pos.Y == 1 || pos.Y == mapSize - 2) ? mapSize - 2 : mapSize - 1, pos.Y),
            DirectionType.Down => new TilePosition(pos.X, (pos.X == 1 || pos.X == mapSize - 2) ? 1 : 0),
            //DirectionType.Left
            _ => new TilePosition((pos.Y == 1 || pos.Y == mapSize - 2) ? 1 : 0, pos.Y)
        };

    /// <summary>
    /// Клетка, в которой герой оказывается после шага на клетку target:
    /// пушка выстреливает его в воду, с остальных клеток он никуда не переносится.
    /// Запреты героя, запреты атаки и гибель для шага на пушку проверяем на клетке приводнения
    /// </summary>
    private TilePosition GetLandingPosition(TilePosition target)
    {
        var tile = Map[target.Position];
        return tile.Type == TileType.Cannon
            ? GetCannonFly(tile.Direction, target.Position, MapSize)
            : target;
    }

    public Position GetShipLanding(Position pos)
    {
        if (pos.X == 0)
            return new Position(1, pos.Y);

        if (pos.X == MapSize - 1)
            return new Position(MapSize - 2, pos.Y);

        if (pos.Y == 0)
            return new Position(pos.X, 1);

        if (pos.Y == MapSize - 1)
            return new Position(pos.X, MapSize - 2);

        throw new Exception("Wrong ship position");
    }

    private static IEnumerable<Position> GetArrowsDeltas(int arrowsCode, Position source)
    {
        foreach (var delta in ArrowsCodesHelper.GetExitDeltas(arrowsCode))
        {
            yield return new Position(source.X + delta.X, source.Y + delta.Y);
        }
    }

    /// <summary>
    /// Все возможные цели для плавающего пирата
    /// </summary>
    private IEnumerable<Position> GetPossibleSwimming(Position pos)
    {
        return GetNearDeltas(pos).Where(IsValidMapPosition).Where(x => Map[x].Type == TileType.Water);
    }

    private static bool WasCheckedBefore(List<CheckedPosition> alreadyCheckedList, CheckedPosition currentCheck)
    {
        foreach (var info in alreadyCheckedList)
        {
            if (info.Position == currentCheck.Position)
            {
                if (info.IncomeDelta == null || info.IncomeDelta == currentCheck.IncomeDelta) 
                    return true;
            }
        }
            
        return false;
    }
    
    public static int Distance(Position pos1, Position pos2)
    {
        int deltaX = Math.Abs(pos1.X - pos2.X);
        int deltaY = Math.Abs(pos1.Y - pos2.Y);
        return Math.Max(deltaX, deltaY);
    }
}
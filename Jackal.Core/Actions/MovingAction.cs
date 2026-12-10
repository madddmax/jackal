using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Actions;

internal class MovingAction(TilePosition from, TilePosition to, TilePosition prev, bool isShipMoving = false) : IGameAction
{
    public TilePosition To = to;

    public void Act(Game game, Pirate pirate)
    {
        Board board = game.Board;
        Map map = board.Map;

        Team ourTeam = board.Teams[pirate.TeamId];
        Team? allyTeam = ourTeam.AllyTeamId.HasValue 
            ? board.Teams[ourTeam.AllyTeamId.Value] 
            : null;
            
        Tile targetTile = map[To.Position];
        Tile sourceTile = map[from.Position];
        Tile prevTile = map[prev.Position];
            
        // открываем закрытую клетку
        bool newTile = false;
        if (targetTile.Type == TileType.Unknown)
        {
            targetTile = board.OpenTile(To.Position);
            game.LastActionTurnNumber = game.TurnNumber;
            game.CoinsOnMap += targetTile.CoinsCount();
            game.CoinsOnMap += targetTile.BigCoinsCount() * Constants.BigCoinValue;
            newTile = true;
        }
        
        // воздушный шар переносит сразу на наш корабль
        if (targetTile.Type == TileType.Balloon)
        {
            To = new TilePosition(ourTeam.ShipPosition);
        }
            
        // пушка выстреливает сразу в воду
        if (targetTile.Type == TileType.Cannon)
        {
            To = Board.GetCannonFly(targetTile.Direction, To.Position, board.MapSize);
        }
            
        // ходим по задерживающей клетке
        if (newTile && targetTile.Type == TileType.Spinning)
        {
            To = new TilePosition(To.Position, targetTile.SpinningCount - 1);
        }
            
        // нашли карамбу
        if (targetTile is { Type: TileType.Caramba, Used: false })
        {
            // проходим по всем командам и собираем пиратов на кораблях
            foreach (var team in board.Teams)
            {
                foreach (var pirateOnMap in team.Pirates)
                {
                    if (pirateOnMap.Position.Position == team.ShipPosition)
                        continue;

                    // возвращаем пирата на его корабль
                    game.MovePirateToTheShip(pirateOnMap);
                }
            }
                
            To = new TilePosition(ourTeam.ShipPosition);
            targetTile.Used = true;
        }
        
        // нашли разлом
        if (targetTile is { Type: TileType.Quake, Used: false })
        {
            game.SubTurn.QuakePhase = 2;
            game.NeedSubTurnPirate = pirate;
            game.PrevSubTurnPosition = prev;
            targetTile.Used = true;
        }
        
        // нашли Бен Ганна не маяком
        if (targetTile is { Type: TileType.BenGunn, Used: false } && 
            game.SubTurn.LighthouseViewCount == 0)
        {
            game.AddPirate(pirate.TeamId, To, PirateType.BenGunn);
            targetTile.Used = true;
        }

        // нашли Пятницу не маяком
        if (targetTile is { Type: TileType.Friday, Used: false } &&
            game.SubTurn.LighthouseViewCount == 0)
        {
            game.AddPirate(pirate.TeamId, To, PirateType.Friday);
            targetTile.Used = true;
        }

        // нашли миссионера не маяком
        if (targetTile is { Type: TileType.Missioner, Used: false } &&
            game.SubTurn.LighthouseViewCount == 0)
        {
            game.AddPirate(pirate.TeamId, To, PirateType.Missioner);
            targetTile.Used = true;
        }
        
        // нашли бутылки с ромом не маяком
        if (targetTile is { Type: TileType.RumBottle, Used: false } &&
            game.SubTurn.LighthouseViewCount == 0)
        {
            // миссионер в обычном состоянии и Пятница выпивают по одной бутылке,
            // остальные бутылки переходят к команде и союзнику,
            // обычный пират забирает все бутылки; бутылок на клетке не остаётся
            bool isNormalMissioner = pirate is { Type: PirateType.Missioner, IsFallen: false };
            int bottles = isNormalMissioner || pirate.Type == PirateType.Friday
                ? targetTile.Code - 1
                : targetTile.Code;
            board.Teams[pirate.TeamId].RumBottles += bottles;
            if (allyTeam != null)
            {
                allyTeam.RumBottles += bottles;
            }

            targetTile.Used = true;

            if (isNormalMissioner)
            {
                // миссионер спился
                game.SetMissionerFallen(pirate);
            }
            else if (pirate.Type == PirateType.Friday)
            {
                // Пятница не переносит ром - гибнет
                game.KillPirate(pirate);
                return;
            }
        }
        
        // нашли хи-хи траву не маяком:
        // режим уже активен - ход открытия и так чужой, добавляем по ходу на каждую команду,
        // режим не активен - +1 компенсирует декремент счетчика в конце текущего хода
        if (targetTile is { Type: TileType.Cannabis, Used: false } &&
            game.SubTurn.LighthouseViewCount == 0)
        {
            game.SubTurn.CannabisTurnCount +=
                board.Teams.Length + (game.SubTurn.CannabisTurnCount == 0 ? 1 : 0);
            targetTile.Used = true;
        }
            
        // просматриваем карту с маяка,
        // перезатираем просматриваемую клетку текущей позицией пирата,
        // важно вызвать после всех установок поля to
        if (game.SubTurn.LighthouseViewCount > 0)
        {
            game.SubTurn.LighthouseViewCount--;
            To = pirate.Position;

            if (targetTile.Type == TileType.Hole)
            {
                var holeTiles = board.AllTiles(x => x.Type == TileType.Hole).ToList();
                if (holeTiles.Count == 2)
                {
                    // открыли вторую дыру - пираты меняются местами
                    game.SwapPiratePosition(holeTiles[0], holeTiles[1]);
                }
            }

            // нашли хи-хи траву маяком -
            // сработает сразу после окончания всех просмотров карты с маяка
            if (targetTile is { Type: TileType.Cannabis, Used: false })
            {
                game.SubTurn.PendingCannabisCount++;
                targetTile.Used = true;
            }
        }
            
        // нашли маяк
        if (targetTile is { Type: TileType.Lighthouse, Used: false })
        {
            var unknownTilesCount = game.Board.AllTiles(x => x.Type == TileType.Unknown).Count();
            var remainedTilesViewCount = unknownTilesCount - game.SubTurn.LighthouseViewCount;
            game.SubTurn.LighthouseViewCount += remainedTilesViewCount < 4 ? remainedTilesViewCount : 4;
            targetTile.Used = true;
        }

        // хи-хи трава, открытая с маяка, срабатывает сразу после окончания
        // всех просмотров карты с маяка (включая следующий маяк, если он был открыт):
        // режим уже активен - добавляем по ходу на каждую команду за каждую открытую траву,
        // режим не активен - +1 компенсирует декремент счетчика в конце текущего хода
        if (game.SubTurn.LighthouseViewCount == 0 && game.SubTurn.PendingCannabisCount > 0)
        {
            game.SubTurn.CannabisTurnCount +=
                game.SubTurn.PendingCannabisCount * board.Teams.Length +
                (game.SubTurn.CannabisTurnCount == 0 ? 1 : 0);
            game.SubTurn.PendingCannabisCount = 0;
        }
            
        targetTile = map[To.Position];
        TileLevel targetTileLevel = map[To];
        TileLevel fromTileLevel = map[from];

        // корабль, наехавший на пловца, убивает его, а не переманивает,
        // проверяем пока корабль ещё не сдвинулся;
        // нырок в воду по стрелке с корабля корабль не двигает
        bool isShipMove = isShipMoving;

        if (isShipMoving &&
            from.Position == ourTeam.ShipPosition &&
            targetTile.Type == TileType.Water &&
            Board.GetPossibleShipMoves(ourTeam.ShipPosition, game.Board.MapSize).Contains(To.Position)) 
        {
            // двигаем свой корабль
            var pirateOnShips = map[ourTeam.ShipPosition].Pirates;
            foreach (var pirateOnShip in pirateOnShips)
            {
                pirateOnShip.Position = To;
                targetTileLevel.Pirates.Add(pirateOnShip);
            }
            ourTeam.ShipPosition = To.Position;
            sourceTile.Pirates.Clear();
        }
        else if (isShipMoving &&
                 allyTeam != null &&
                 from.Position == allyTeam.ShipPosition &&
                 targetTile.Type == TileType.Water &&
                 Board.GetPossibleShipMoves(allyTeam.ShipPosition, game.Board.MapSize).Contains(To.Position))
        {
            // двигаем союзный корабль
            var pirateOnShips = map[allyTeam.ShipPosition].Pirates;
            foreach (var pirateOnShip in pirateOnShips)
            {
                pirateOnShip.Position = To;
                targetTileLevel.Pirates.Add(pirateOnShip);
            }
            allyTeam.ShipPosition = To.Position;
            sourceTile.Pirates.Clear();
        }
        else
        {
            // двигаем своего пирата
            fromTileLevel.Pirates.Remove(pirate);

            pirate.Position = To;
            targetTileLevel.Pirates.Add(pirate);
        }

        // после захода на неиспользованный самолет даем выбор: улететь или остаться
        bool airplaneEntered = targetTile is { Used: false, Type: TileType.Airplane } &&
                               from != To;

        if (game.SubTurn.LighthouseViewCount > 0 || airplaneEntered)
        {
            game.NeedSubTurnPirate = pirate;
            game.PrevSubTurnPosition = prev;
        }
        
        // заход в дыру, не из дыры
        bool noAttackInHole = false;
        if (targetTile.Type == TileType.Hole && !game.SubTurn.FallingInTheHole)
        {
            var holeTiles = board.AllTiles(x => x.Type == TileType.Hole).ToList();

            var freeHoleTiles = holeTiles
                .Where(x => x.Position != targetTile.Position && x.HasNoEnemy(ourTeam.EnemyTeamIds))
                .ToList();

            if(holeTiles.Count == 1)
            {
                // пират застрял в единственной дыре,
                // герои разных команд находятся в ней, не атакуя друг друга
                pirate.IsInHole = true;
                noAttackInHole = true;
            }
            else if (newTile && holeTiles.Count == 2)
            {
                // открыли вторую дыру - пираты меняются местами,
                // при переносе герои разных команд не атакуют друг друга
                game.SwapPiratePosition(holeTiles[0], holeTiles[1]);
                noAttackInHole = true;
            }
            else if (freeHoleTiles.Count >= 1)
            {
                // даем выбор куда идти, брать монету или нет:
                // доступная одна свободная дыра, но на ней монета или идем с монетой
                // доступно несколько свободных дыр
                game.NeedSubTurnPirate = pirate;
                game.PrevSubTurnPosition = prev;
                game.SubTurn.FallingInTheHole = true;
            }
        }

        if (newTile && targetTile.Type is TileType.Arrow or TileType.Horse or TileType.Ice or TileType.Crocodile)
        {
            // самолетом открыли лёд - полет продолжается, с клетки льда можно улететь дальше
            var airplaneFlying = targetTile.Type == TileType.Ice &&
                                 (prevTile is { Type: TileType.Airplane, Used: false } ||
                                  game.SubTurn.AirplaneFlying);

            AvailableMovesTask task = new AvailableMovesTask(pirate.TeamId, To, prev, pirate.Type, pirate.IsFallen);
            
            Position[] allyShips = allyTeam != null
                ? [ourTeam.ShipPosition, allyTeam.ShipPosition]
                : [ourTeam.ShipPosition];
            
            List<AvailableMove> moves = game.Board.GetAllAvailableMoves(
                task,
                task.Source,
                task.Prev,
                new SubTurnState { TileJustOpened = true },
                allyShips
            );

            if (moves.Count == 0 && 
                !airplaneFlying)
            {
                // другого продолжения хода нет, а стрелка или лёд ведут на клетку с ромом:
                // Пятницу заносит туда, шаг на клетку отдаёт ром - он выпивает одну бутылку и гибнет,
                // остальные бутылки уходят команде; выходов на ром несколько - Пятницу заносит на первый из них
                if (task.ForcedFridayRumMoves.FirstOrDefault() is { } forcedRumMove)
                {
                    forcedRumMove.ActionList.Act(game, pirate);
                    return;
                }

                game.KillPirate(pirate);
                return;
            }
                
            game.NeedSubTurnPirate = pirate;
            game.PrevSubTurnPosition = prev;
            game.SubTurn.AirplaneFlying = airplaneFlying;
            game.SubTurn.TileJustOpened = true;
            game.SubTurn.AirplaneEntered = false;
        }
        else
        {
            game.SubTurn.AirplaneFlying = false;
            game.SubTurn.TileJustOpened = false;
            game.SubTurn.AirplaneEntered = airplaneEntered;
        }
            
        // отмечаем, что мы использовали самолет - любой уход с него, включая перелет с возвратом
        // на ту же клетку; отказ от полета идет отдельным действием и самолет не расходует
        if(sourceTile is { Type: TileType.Airplane, Used: false })
            sourceTile.Used = true;
                
        if(prevTile is { Type: TileType.Airplane, Used: false })
            prevTile.Used = true;

        // проверяем, не попадаем ли мы на чужой корабль - тогда мы погибли
        IEnumerable<Position> enemyShips = game.Board.Teams
            .Where(x => ourTeam.EnemyTeamIds.Contains(x.Id))
            .Select(x => x.ShipPosition);
            
        if (enemyShips.Contains(To.Position))
        {
            game.KillPirate(pirate);
            return;
        }
        
        // в единственной пещере и при переносе между пещерами герои не атакуют друг друга
        if (!noAttackInHole && targetTileLevel.Pirates.Any(x => x.TeamId == pirate.TeamId))
        {
            // убиваем чужих пиратов
            var enemyPirates = targetTileLevel.Pirates
                .Where(x => ourTeam.EnemyTeamIds.Contains(x.TeamId))
                .ToList();

            // обычного миссионера нельзя атаковать:
            // напавший на него случайно погибает,
            // а Пятница - вместе со всеми Пятницами и миссионерами в обычном состоянии на клетке
            bool targetHasEnemyNormalMissioner = enemyPirates
                .Any(x => x is { Type: PirateType.Missioner, IsFallen: false });
            if (targetHasEnemyNormalMissioner && targetTile.Type != TileType.Jungle)
            {
                if (pirate.Type == PirateType.Friday)
                {
                    // Пятница атакует миссионера - на клетке погибают все Пятницы
                    // и все миссионеры в обычном состоянии
                    game.KillFridaysAndNormalMissioners(targetTileLevel.Pirates);
                    return;
                }

                game.KillPirate(pirate);
                return;
            }

            // Пятница не умеет атаковать - оказавшись на клетке с врагами, он гибнет
            if (pirate.Type == PirateType.Friday &&
                enemyPirates.Count > 0 &&
                targetTile.Type != TileType.Jungle)
            {
                game.KillPirate(pirate);
                return;
            }

            // миссионер в обычном состоянии не умеет атаковать:
            // оказавшись на клетке с врагами, он гибнет,
            // а вместе с врагом-Пятницей - на клетке погибают все Пятницы
            // и все миссионеры в обычном состоянии
            if (pirate is { Type: PirateType.Missioner, IsFallen: false } &&
                enemyPirates.Count > 0 &&
                targetTile.Type != TileType.Jungle)
            {
                if (enemyPirates.Any(x => x.Type == PirateType.Friday))
                {
                    // миссионер атакует Пятницу - на клетке погибают все Пятницы
                    // и все миссионеры в обычном состоянии
                    game.KillFridaysAndNormalMissioners(targetTileLevel.Pirates);
                    return;
                }

                game.KillPirate(pirate);
                return;
            }

            foreach (var enemyPirate in enemyPirates)
            {
                if (targetTile.Type == TileType.Jungle)
                    continue;

                if (enemyPirate.Type == PirateType.Friday && !isShipMove)
                {
                    // людоед съедает нападающего раньше, чем тот успеет перетащить Пятницу,
                    // в остальных случаях Пятница безропотно переходит на сторону атакующего
                    // и остаётся на той же клетке
                    if (targetTile.Type != TileType.Cannibal)
                        game.ChangePirateTeam(enemyPirate, pirate.TeamId);

                    continue;
                }

                if (targetTile.Type == TileType.Water)
                {
                    // побеждённый в воде гибнет, на свой корабль он не возвращается
                    game.KillPirate(enemyPirate);
                    continue;
                }

                game.MovePirateToTheShip(enemyPirate);
            }
        }
        
        switch (targetTile.Type)
        {
            case TileType.RumBarrel:
                if (pirate is { Type: PirateType.Missioner, IsFallen: false })
                {
                    // миссионер спивается и пропускает следующий ход команды
                    game.SetMissionerFallen(pirate);
                    pirate.DrunkSinceTurnNumber = game.TurnNumber;
                    pirate.IsDrunk = true;
                    break;
                }

                if (pirate.Type == PirateType.Friday)
                {
                    // Пятница не переносит ром
                    game.KillPirate(pirate);
                    return;
                }

                // проводим пьянку для пирата
                pirate.DrunkSinceTurnNumber = game.TurnNumber;
                pirate.IsDrunk = true;
                break;
            case TileType.Trap:
                if (targetTile.Pirates.Count > 1)
                {
                    foreach (Pirate pirateOnTile in targetTile.Pirates)
                    {
                        pirateOnTile.IsInTrap = false;
                    }
                }
                else if (pirate.Type != PirateType.Friday)
                {
                    // Пятница сам выбирается из ловушки
                    pirate.IsInTrap = true;
                }
                break;
            case TileType.Cannibal when pirate.Type != PirateType.Friday:
                // Пятница не боится папу-людоеда
                game.KillPirate(pirate);
                return;
        }
    }
}
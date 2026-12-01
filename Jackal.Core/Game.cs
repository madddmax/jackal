using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Actions;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;
using Newtonsoft.Json;

namespace Jackal.Core;

public record GameRequest(
    // данные по карте todo подумать об объединении
    int MapSize,
    IMapGenerator MapGenerator,
    
    // данные по игрокам
    IPlayer[] Players,
    GameModeType GameMode = GameModeType.FreeForAll,
    int PiratesPerPlayer = 3
);

public class Game : ICompletable
{
    private readonly IPlayer[] _players;

    public readonly Board Board;
        
    /// <summary>
    /// Открытое золото на карте
    /// </summary>
    public int CoinsOnMap;

    /// <summary>
    /// Потерянные монеты
    /// </summary>
    public int LostCoins;

    /// <summary>
    /// Есть ли на карте клетка с Пятницей,
    /// секретные данные о карте, поэтому не сериализуем
    /// </summary>
    [JsonIgnore]
    public bool FridayTileExists { get; internal set; }

    /// <summary>
    /// Найден ли Пятница (пират присоединился к команде)
    /// </summary>
    public bool FridayWasFound;

    /// <summary>
    /// Погиб ли Пятница
    /// </summary>
    public bool FridayWasKilled;

    /// <summary>
    /// Найден ли миссионер (пират присоединился к команде)
    /// </summary>
    public bool MissionerWasFound;

    /// <summary>
    /// Спился ли миссионер после первого использования рома
    /// </summary>
    public bool MissionerWasFallen;

    /// <summary>
    /// Ожидается дополнительный ход той же команды,
    /// после использования рома на миссионере или Пятнице очередь хода не меняется
    /// </summary>
    public bool ExtraTurnPending;

    /// <summary>
    /// Сколько раз за игру покупали клетку за монету
    /// (любыми командами)
    /// </summary>
    public int BuyTileTurnCount;

    /// <summary>
    /// Режим игры
    /// </summary>
    public readonly GameModeType GameMode;
    
    /// <summary>
    /// Рэндом для выбора игровых сообщений
    /// </summary>
    public readonly int MessagesKitRandom = new Random().Next();
    
    /// <summary>
    /// Индекс набора игровых сообщений
    /// </summary>
    [JsonIgnore]
    private int MessagesKitIndex => Math.Abs(MessagesKitRandom % GameMessages.Kit.Length);

    /// <summary>
    /// Игровое сообщение
    /// </summary>
    [JsonIgnore]
    public string GameMessage { get; private set; }

    public DateTime LastTurnTime;
    
    public Game(GameRequest request)
    {
        _players = request.Players;
        GameMode = request.GameMode;

        foreach (var player in _players)
        {
            player.OnNewGame();
        }

        Board = new Board(request);
        FridayTileExists = ValidateSpecialTiles();
        GameMessage = GameMessages.Kit[MessagesKitIndex][0];
        LastTurnTime = DateTime.Now;
    }

    public void Turn()
    {
        var result = GetAvailableMoves(CurrentTeamId);

        NeedSubTurnPirate = null;
        PrevSubTurnPosition = null;

        if (result.AvailableMoves.Count > 0)
        {
            // есть возможные ходы
            var gameState = new GameState
            {
                AvailableMoves = result.AvailableMoves.ToArray(),
                Board = Board,
                TeamId = CurrentTeamId,
                UserId = Board.Teams[CurrentPlayerIndex].UserId,
                PlayerName = Board.Teams[CurrentPlayerIndex].PlayerName
            };
            var (moveNum, pirateId) = CurrentPlayer.OnMove(gameState);

            var move = result.AvailableMoves[moveNum];
            var currentTeamPirates = Board.GetMoveActors(CurrentTeamId, move);

            var pirate = currentTeamPirates.FirstOrDefault(x => x.Id == pirateId) ?? currentTeamPirates.First();
            IGameAction action = result.Actions[moveNum];
            action.Act(this, pirate);
        }

        CheckMissionerAndFriday();

        // герой погиб посреди составного хода - прерываем цепочку ходов
        if (NeedSubTurnPirate != null &&
            Board.Teams[CurrentTeamId].Pirates.All(p => p != NeedSubTurnPirate))
        {
            NeedSubTurnPirate = null;
            PrevSubTurnPosition = null;
        }

        Team ourTeam = Board.Teams[CurrentTeamId];
        ourTeam.WasteTime += DateTime.Now - LastTurnTime;
        LastTurnTime = DateTime.Now;

        if (NeedSubTurnPirate == null && ExtraTurnPending == false)
        {
            //также протрезвляем всех пиратов, которые начали бухать раньше текущего хода
            foreach (Pirate pirate in Board.Teams[CurrentTeamId].Pirates.Where(x => x.IsDrunk && x.DrunkSinceTurnNumber < TurnNumber))
            {
                pirate.DrunkSinceTurnNumber = null;
                pirate.IsDrunk = false;
            }

            TurnNumber++;
            SubTurn.Clear();
        }

        ExtraTurnPending = false;

        (IsGameOver, string gameOverMessage) = CheckGameOver();

        if (IsGameOver)
        {
            var maxCoins = Board.Teams.Max(x => x.Coins);
            var winners = Board.Teams.Length == 1 || Board.Teams.Any(x => x.Coins != maxCoins)
                ? string.Join(" и ", Board.Teams.Where(x => x.Coins == maxCoins).Select(x => x.PlayerName))
                : "дружбы";
            
            GameMessage = $"Победа {winners} путём {gameOverMessage}!";
        }
        else
        {
            var gameMessages = GameMessages.Kit[MessagesKitIndex];
            GameMessage = gameMessages[TurnNumber / _players.Length % gameMessages.Length];
        }
    }

    /// <summary>
    /// TODO-MAD является результатом действия -
    /// Пират которому требуется дополнительный ход 
    /// </summary>
    public Pirate? NeedSubTurnPirate { private get; set; }
        
    /// <summary>
    /// TODO-MAD является результатом действия -
    /// Предыдущая позиция пирата которому требуется дополнительный ход
    /// </summary>     
    public TilePosition? PrevSubTurnPosition { get; set; }

    /// <summary>
    /// TODO-MAD является результатом действия -
    /// Состояние дополнительного хода
    /// </summary>
    public SubTurnState SubTurn { get; } = new();
    
    public List<Move> GetAvailableMoves()
    {
        var result = GetAvailableMoves(CurrentTeamId);
        return result.AvailableMoves;
    }

    private AvailableMoveResult GetAvailableMoves(int teamId)
    {
        var result = new AvailableMoveResult();
        var targets = new List<AvailableMove>();
            
        Team ourTeam = Board.Teams[teamId];
        Team? allyTeam = ourTeam.AllyTeamId.HasValue 
            ? Board.Teams[ourTeam.AllyTeamId.Value] 
            : null;
        
        if (SubTurn.CannabisTurnCount == 0 &&
            ourTeam.RumBottles > 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null)
        {
            // Пятница выходит из ловушки и с задерживающей клетки сам, бутылка ему не нужна,
            // миссионер в обычном состоянии за бутылку в одиночку не уходит
            IEnumerable<Pirate> piratesWithRumBottles = ourTeam.Pirates
                .Where(x => x.Type != PirateType.Friday)
                .Where(x => x is not { Type: PirateType.Missioner, IsFallen: false })
                .Where(x => x.IsInTrap || x.Position.Level > 0);
            foreach (var pirate in piratesWithRumBottles)
            {
                AvailableMovesTask task = new AvailableMovesTask(teamId, pirate.Position, pirate.Position);
                
                Position[] allyShips = allyTeam != null
                    ? [ourTeam.ShipPosition, allyTeam.ShipPosition]
                    : [ourTeam.ShipPosition];
                
                List<AvailableMove> moves = Board.GetAllAvailableMoves(
                    task,
                    task.Source,
                    task.Prev,
                    new SubTurnState { DrinkRumBottle = true },
                    allyShips
                );
                foreach (var move in moves)
                {
                    var drinkRumBottleAction = new DrinkRumBottleAction();
                    move.ActionList.AddFirstAction(drinkRumBottleAction);
                    move.MoveType = move.MoveType switch
                    {
                        MoveType.WithCoin => MoveType.WithRumBottleAndCoin,
                        MoveType.WithBigCoin => MoveType.WithRumBottleAndBigCoin,
                        _ => MoveType.WithRumBottle
                    };
                }
                
                targets.AddRange(moves);
            }
        }

        // использование бутылки с ромом на миссионере в обычном состоянии,
        // миссионер может быть как своей, так и чужой команды,
        // застрявшие в пещере герои не могут ни тратить ром, ни получать его
        if (SubTurn.CannabisTurnCount == 0 &&
            ourTeam.RumBottles > 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null)
        {
            var missioner = Board.AllPirates
                .FirstOrDefault(x => x is { Type: PirateType.Missioner, IsFallen: false, IsInHole: false });
            if (missioner != null)
            {
                // бутылку на миссионера могут потратить обычный пират и Бен Ганн,
                // находящиеся на той же клетке (без учета уровней) или на соседней клетке
                IEnumerable<Pirate> piratesNearMissioner = ourTeam.Pirates
                    .Where(x => x.IsActive)
                    .Where(x => x.Type is PirateType.Usual or PirateType.BenGunn)
                    .Where(x => x.IsInTrap == false)
                    .Where(x => x.IsInHole == false)
                    .Where(x => Board.Distance(x.Position.Position, missioner.Position.Position) <= 1);
                foreach (var pirate in piratesNearMissioner)
                {
                    targets.Add(AvailableMoveFactory.RumOnMissionerMove(pirate.Position, missioner.Position));
                }
            }
        }

        // использование бутылки с ромом на Пятнице: бутылка тратится, Пятница исчезает,
        // Пятница может быть как своей (дружественной), так и чужой команды,
        // застрявшие в пещере герои не могут ни тратить ром, ни получать его
        if (SubTurn.CannabisTurnCount == 0 &&
            ourTeam.RumBottles > 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null)
        {
            var friday = Board.AllPirates
                .FirstOrDefault(x => x is { Type: PirateType.Friday, IsInHole: false });
            if (friday != null)
            {
                // бутылку на Пятницу может потратить любой герой команды, кроме самой Пятницы
                // и миссионера в обычном состоянии,
                // находящийся на той же клетке (без учета уровней) или на соседней клетке
                IEnumerable<Pirate> piratesNearFriday = ourTeam.Pirates
                    .Where(x => x.IsActive)
                    .Where(x => x.Type != PirateType.Friday)
                    .Where(x => x is not { Type: PirateType.Missioner, IsFallen: false })
                    .Where(x => Board.Distance(x.Position.Position, friday.Position.Position) <= 1);
                foreach (var pirate in piratesNearFriday)
                {
                    targets.Add(AvailableMoveFactory.RumOnFridayMove(pirate.Position, friday.Position));
                }
            }
        }

        IEnumerable<Pirate> activePirates = NeedSubTurnPirate != null
            ? new[] { NeedSubTurnPirate }
            : ourTeam.Pirates.Where(x => x.IsActive);
        
        foreach (var pirate in activePirates)
        {
            TilePosition prev = PrevSubTurnPosition ?? pirate.Position;
            AvailableMovesTask task = new AvailableMovesTask(teamId, pirate.Position, prev, pirate.Type, pirate.IsFallen);

            Position[] allyShips = allyTeam != null
                ? [ourTeam.ShipPosition, allyTeam.ShipPosition]
                : [ourTeam.ShipPosition];

            List<AvailableMove> moves = Board.GetAllAvailableMoves(
                task,
                task.Source,
                task.Prev,
                SubTurn,
                allyShips
            );
            targets.AddRange(moves);
        }

        // покупка новой клетки за монету:
        // ход доступен в начале хода (не сабтёрн, не трава и не ход после использования рома на миссионере или Пятнице),
        // только если у команды есть другие ходы, не более одного раза за игру,
        // у команды (или команды-союзника) есть монета на счету,
        // в колоде остались нераспределенные клетки
        // и на карте ещё есть закрытая клетка
        if (SubTurn.CannabisTurnCount == 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null &&
            targets.Count > 0 &&
            BuyTileTurnCount < 1 &&
            ourTeam.BuyTileUsed == false &&
            (allyTeam == null || allyTeam.BuyTileUsed == false) &&
            (ourTeam.Coins > 0 || (allyTeam != null && allyTeam.Coins > 0)) &&
            Board.Generator.HasUnassignedTiles &&
            Board.AllTiles(x => x.Type == TileType.Unknown).Any())
        {
            // ход делает любой активный пират команды, сама покупка его не перемещает
            var actor = ourTeam.Pirates.FirstOrDefault(x => x.IsActive);
            if (actor != null)
            {
                // открытых пещер на карте ровно две - купить одну из них нельзя,
                // иначе оставшаяся станет единственной открытой пещерой
                bool twoOpenHoles = Board.AllTiles(x => x.Type == TileType.Hole).Count() == 2;

                // открытые клетки, на которых ничего не лежит и никто не стоит,
                // неиспользованные клетки с ромом, Бен Ганном, Пятницей, миссионером и самолетом,
                // открытые с маяка, купить нельзя,
                // а также пещеру, если открытых пещер на карте ровно две
                IEnumerable<Tile> buyTiles = Board.AllTiles(x =>
                    x.Type != TileType.Unknown &&
                    x.Type != TileType.Water &&
                    (x.Type != TileType.Hole || twoOpenHoles == false) &&
                    x.Coins == 0 &&
                    x.BigCoins == 0 &&
                    x.Levels.SelectMany(l => l.Pirates).Any() == false &&
                    x is not { Used: false, Type: TileType.RumBottle or TileType.BenGunn or TileType.Friday or TileType.Missioner or TileType.Airplane }
                );
                foreach (var tile in buyTiles)
                {
                    targets.Add(AvailableMoveFactory.BuyTileMove(actor.Position, new TilePosition(tile.Position)));
                }
            }
        }

        foreach (var availableMove in targets)
        {
            var move = availableMove.ToMove;
            if (result.AvailableMoves.Exists(x => x == move))
                continue;

            result.AvailableMoves.Add(move);
            result.Actions.Add(availableMove.ActionList);
        }

        return result;
    }

    /// <summary>
    /// Конец игры
    /// </summary>
    public bool IsGameOver { get; private set; }

    public bool IsCompleted => IsGameOver;

    /// <summary>
    /// Текущий ход - определяет какая команда ходит
    /// </summary>
    public int TurnNumber { get; private set; }
        
    /// <summary>
    /// Последний ход когда производилось действие:
    /// открытие новой клетки или перенос монеты 
    /// </summary>
    public int LastActionTurnNumber { get; internal set; }

    /// <summary>
    /// ИД команды пиратов чей ход
    /// </summary>
    public int CurrentTeamId => TurnNumber % _players.Length;

    /// <summary>
    /// Индекс игрока чей ход,
    /// отличается от ИД команды при розыгрыше хи-хи травы
    /// </summary>
    public int CurrentPlayerIndex => (TurnNumber + (SubTurn.CannabisTurnCount > 0 ? 1 : 0)) % _players.Length;
    
    /// <summary>
    /// Игрок который ходит
    /// </summary>
    public IPlayer CurrentPlayer => _players[CurrentPlayerIndex];

    /// <summary>
    /// Убрать пирата с карты
    /// </summary>
    public void KillPirate(Pirate pirate)
    {
        if (pirate.Type == PirateType.Friday)
        {
            // Пятница погиб
            FridayWasKilled = true;
        }

        int teamId = pirate.TeamId;
        Board.Teams[teamId].Pirates = Board.Teams[teamId].Pirates.Where(x => x != pirate).ToArray();
        var tile = Board.Map[pirate.Position];
        tile.Pirates.Remove(pirate);

        Board.DeadPirates ??= [];
        Board.DeadPirates.Add(pirate);
    }

    /// <summary>
    /// Проверка встречи миссионера в обычном состоянии и Пятницы:
    /// если после хода они оказались на одной клетке и на одном уровне,
    /// в том числе на одном корабле или после срабатывания клетки Карамба - погибают оба,
    /// кроме случая, когда оба находятся в единственной открытой пещере
    /// </summary>
    private void CheckMissionerAndFriday()
    {
        var friday = Board.AllPirates.FirstOrDefault(x => x.Type == PirateType.Friday);
        var missioner = Board.AllPirates.FirstOrDefault(x => x is { Type: PirateType.Missioner, IsFallen: false });
        if (friday != null && missioner != null && friday.Position == missioner.Position)
        {
            // в единственной открытой пещере герои не атакуют друг друга
            if (Board.Map[friday.Position.Position].Type == TileType.Hole &&
                Board.AllTiles(x => x.Type == TileType.Hole).Count() == 1)
            {
                return;
            }

            KillPirate(friday);
            KillPirate(missioner);
        }
    }

    /// <summary>
    /// Миссионер спился/сорвался после первого использования рома
    /// </summary>
    public void SetMissionerFallen(Pirate pirate)
    {
        pirate.IsFallen = true;
        MissionerWasFallen = true;
    }

    /// <summary>
    /// Добавить нового пирата на карту на открытую клетку
    /// </summary>
    public void AddPirate(int teamId, TilePosition position, PirateType type)
    {
        if (Board.Map[position.Position].Type == TileType.Unknown)
        {
            throw new Exception("Tile must not be Unknown");
        }

        if (type == PirateType.Friday)
        {
            // Пятница найден - присоединился к команде
            FridayWasFound = true;
        }

        if (type == PirateType.Missioner)
        {
            // миссионер найден - присоединился к команде
            MissionerWasFound = true;
        }

        var newPirate = new Pirate(teamId, position, type);
        Board.Teams[teamId].Pirates = Board.Teams[teamId].Pirates.Concat(new[] { newPirate }).ToArray();
            
        var tile = Board.Map[position];
        tile.Pirates.Add(newPirate);
    }

    /// <summary>
    /// Переместить пирата на его корабль
    /// </summary>
    public void MovePirateToTheShip(Pirate pirate)
    {
        var team = Board.Teams[pirate.TeamId];
        var pirateTileLevel = Board.Map[pirate.Position];
            
        pirate.Position = new TilePosition(team.ShipPosition);
        Board.Map[team.ShipPosition].Pirates.Add(pirate);
        pirateTileLevel.Pirates.Remove(pirate);
            
        pirate.ResetEffects();
    }

    /// <summary>
    /// Переманить пирата в другую команду,
    /// Пятница переходит на сторону атакующего и остаётся на той же клетке
    /// </summary>
    public void ChangePirateTeam(Pirate pirate, int newTeamId)
    {
        Board.Teams[pirate.TeamId].Pirates = Board.Teams[pirate.TeamId].Pirates
            .Where(x => x != pirate)
            .ToArray();
        Board.Teams[newTeamId].Pirates = Board.Teams[newTeamId].Pirates
            .Concat(new[] { pirate })
            .ToArray();

        pirate.TeamId = newTeamId;
    }

    private void MovePirateToPosition(Pirate pirate, Position position)
    {
        var pirateTileLevel = Board.Map[pirate.Position];
            
        pirate.Position = new TilePosition(position);
        Board.Map[position].Pirates.Add(pirate);
        pirateTileLevel.Pirates.Remove(pirate);
        
        pirate.ResetEffects();
    }

    public void SwapPiratePosition(Tile firstTile, Tile secondTile)
    {
        var pirates = new List<Pirate>(secondTile.Pirates);
        foreach (var movedPirate in firstTile.Pirates)
        {
            MovePirateToPosition(movedPirate, secondTile.Position);
        }

        foreach (var movedPirate in pirates)
        {
            MovePirateToPosition(movedPirate, firstTile.Position);
        }
    }

    private (bool GameOver, string Message) CheckGameOver()
    {
        // золото на клетках с людоедом доступно только живому Пятнице,
        // без него оно не учитывается при подсчете окончания игры
        int inaccessibleCoins = GetInaccessibleCannibalCoins();

        var orderedTeamByCoins = Board.Teams
            .OrderByDescending(x => x.Coins)
            .ToList();

        // игра на несколько игроков
        if (orderedTeamByCoins.Count == 4 && 
            GameMode == GameModeType.TwoPlayersInTeam)
        {
            // свободное золото
            int freeCoins = Board.Generator.TotalCoins - LostCoins - inaccessibleCoins - orderedTeamByCoins.Sum(x => x.Coins) / 2;
            
            // игрок затащил большую часть монет
            int firstTeamCoins = orderedTeamByCoins[0].Coins;
            int secondTeamCoins = orderedTeamByCoins[2].Coins;
            var secondTeamPirates = orderedTeamByCoins[2].Pirates.Length + orderedTeamByCoins[3].Pirates.Length;
            if (freeCoins == 0 ||
                firstTeamCoins > secondTeamCoins + freeCoins || 
                (firstTeamCoins > secondTeamCoins && secondTeamPirates == 0))
            {
                return (true, "доминирования по золоту");
            }
        }
        else if (orderedTeamByCoins.Count > 1)
        {
            // свободное золото
            int freeCoins = Board.Generator.TotalCoins - LostCoins - inaccessibleCoins - orderedTeamByCoins.Sum(x => x.Coins);
            
            // игрок затащил большую часть монет
            int firstTeamCoins = orderedTeamByCoins[0].Coins;
            int secondTeamCoins = orderedTeamByCoins[1].Coins;
            var otherTeamsPirates = orderedTeamByCoins
                .Where(x => x.Id != orderedTeamByCoins[0].Id)
                .Sum(x => x.Pirates.Length);
            
            if (freeCoins == 0 || 
                firstTeamCoins > secondTeamCoins + freeCoins || 
                (firstTeamCoins > secondTeamCoins && otherTeamsPirates == 0))
            {
                return (true, "доминирования по золоту");
            }
        }

        // все клетки открыты и нет золота на карте
        var allTilesOpen = !Board.AllTiles(x => x.Type == TileType.Unknown).Any();
        if (allTilesOpen && CoinsOnMap - inaccessibleCoins == 0)
        {
            return (true, "исследования карты");
        }

        // закончились пираты
        if (Board.AllPirates.All(p => p.IsDisable))
        {
            return (true, "конца всех пиратов");
        }
            
        // защита от яичинга (ходов без открытия клеток или переноса монет)
        if (TurnNumber - 50 * _players.Length > LastActionTurnNumber)
        {
            return (true, "яичинга");
        }

        return (false, "");
    }

    /// <summary>
    /// Недоступное золото на клетках с людоедом:
    /// на карте нет клетки Пятницы, либо Пятница уже погиб
    /// </summary>
    private int GetInaccessibleCannibalCoins()
    {
        if (FridayTileExists == false || FridayWasKilled)
        {
            return Board.AllTiles(x => x.Type == TileType.Cannibal)
                .Sum(x => x.Coins + x.BigCoins * Constants.BigCoinValue);
        }

        return 0;
    }

    /// <summary>
    /// Проверяем что клеток Пятницы и Миссионера на карте не больше одной каждого вида,
    /// клетки этих героев должны быть единственными на игру,
    /// возвращаем есть ли клетка Пятницы
    /// </summary>
    private bool ValidateSpecialTiles()
    {
        int fridayCount = 0;
        int missionerCount = 0;
        for (var x = 1; x <= Board.MapSize - 2; x++)
        {
            for (var y = 1; y <= Board.MapSize - 2; y++)
            {
                var position = new Position(x, y);
                if (Utils.InCorners(position, 1, Board.MapSize - 2))
                {
                    // углы карты - вода
                    continue;
                }

                var tileType = Board.Generator.GetNext(position).Type;
                if (tileType == TileType.Friday)
                {
                    fridayCount++;
                }
                else if (tileType == TileType.Missioner)
                {
                    missionerCount++;
                }
            }
        }

        if (fridayCount > 1 || missionerCount > 1)
        {
            throw new InvalidOperationException(
                "Клеток Пятницы и Миссионера должно быть не больше одной каждого вида на игру");
        }

        return fridayCount > 0;
    }
}
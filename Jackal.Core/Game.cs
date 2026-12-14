using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Actions;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;
using System.Text.Json.Serialization;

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
    /// Есть ли на карте клетка, из которой ещё может появиться Пятница:
    /// закрытая клетка или открытая, но ещё не использованная,
    /// секретные данные о карте, поэтому не сериализуем
    /// </summary>
    [JsonIgnore]
    public bool FridayTileExists =>
        Board.AllTiles(x => x is { Type: TileType.Friday, Used: false }).Any() ||
        Board.AllTiles(x => x.Type == TileType.Unknown && Board.Generator.GetNext(x.Position).Type == TileType.Friday)
            .Any();

    /// <summary>
    /// Есть ли на карте живой Пятница (пират присоединился к команде)
    /// </summary>
    [JsonIgnore]
    public bool FridayIsActive => Board.AllPirates.Any(x => x.Type == PirateType.Friday);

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
        GameMessage = GameMessages.Kit[MessagesKitIndex][0];
        LastTurnTime = DateTime.Now;
    }

    public void Turn()
    {
        var result = GetAvailableMoves(CurrentTeamId);

        int moveNum = 0;
        Guid? pirateId = null;
        if (result.AvailableMoves.Count > 0)
        {
            // есть возможные ходы
            var gameState = new GameState
            {
                AvailableMoves = result.AvailableMoves.ToArray(),
                Board = Board,
                TeamId = CurrentTeamId,
                UserId = Board.Teams[CurrentPlayerIndex].UserId,
                PlayerName = Board.Teams[CurrentPlayerIndex].PlayerName,
                SearchInfo = new GameSearchInfo
                {
                    TurnNumber = TurnNumber,
                    TurnsWithoutMoves = _turnsWithoutMoves,
                    LastActionTurnNumber = LastActionTurnNumber,
                    CoinsOnMap = CoinsOnMap,
                    LostCoins = LostCoins,
                    BuyTileTurnCount = BuyTileTurnCount,
                    ExtraTurnPending = ExtraTurnPending,
                    SubTurn = SubTurn,
                    NeedSubTurnPirate = NeedSubTurnPirate,
                    PrevSubTurnPosition = PrevSubTurnPosition,
                    GameMode = GameMode
                }
            };
            (moveNum, pirateId) = CurrentPlayer.OnMove(gameState);

            // номер хода проверяем до любого изменения состояния игры:
            // иначе при неверном номере сбросится принудительное продолжение хода
            if (moveNum < 0 || moveNum >= result.AvailableMoves.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(moveNum), moveNum, "Move number is out of available moves range");
            }
        }

        // ход без доступных ходов пропускается, но такие ходы считаем подряд:
        // два полных круга без ходов у всех команд - конца игры не миновать
        _turnsWithoutMoves = result.AvailableMoves.Count > 0 ? 0 : _turnsWithoutMoves + 1;

        NeedSubTurnPirate = null;
        PrevSubTurnPosition = null;

        if (result.AvailableMoves.Count > 0)
        {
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

        // обычные ходы команды (без бутылки рома) и ходы с бутылкой на Пятнице или миссионере
        // собираем отдельно: вторые попадают в общий список между ходами за бутылку и обычными ходами,
        // но только если у команды есть обычные ходы
        var usualTargets = new List<AvailableMove>();
        var rumOnHeroTargets = new List<AvailableMove>();
            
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

        // использование бутылки с ромом на миссионере в обычном состоянии -
        // только в начале хода команды: не в продолжении составного хода,
        // не в дополнительном ходе после использования рома и не в ход за чужую команду при траве, -
        // и только если у команды есть обычные ходы;
        // миссионеров на карте может быть несколько, каждый из них может быть как своей, так и чужой команды,
        // застрявшие в пещере герои не могут ни тратить ром, ни получать его
        if (SubTurn.CannabisTurnCount == 0 &&
            ourTeam.RumBottles > 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null)
        {
            var missioners = Board.AllPirates
                .Where(x => x is { Type: PirateType.Missioner, IsFallen: false, IsInHole: false });
            foreach (var missioner in missioners)
            {
                // бутылку на миссионера может потратить любой герой команды, кроме Пятницы
                // и миссионера в обычном состоянии, -
                // находящийся на той же клетке (без учета уровней) или на соседней клетке
                IEnumerable<Pirate> piratesNearMissioner = ourTeam.Pirates
                    .Where(Board.CanSpendRumOnHero)
                    .Where(x => Board.Distance(x.Position.Position, missioner.Position.Position) <= 1);
                foreach (var pirate in piratesNearMissioner)
                {
                    rumOnHeroTargets.Add(AvailableMoveFactory.RumOnMissionerMove(pirate.Position, missioner.Position, missioner.Id));
                }
            }
        }

        // использование бутылки с ромом на Пятнице: бутылка тратится, выбранный Пятница исчезает, -
        // только в начале хода команды и только если у команды есть обычные ходы,
        // как и использование рома на миссионере;
        // Пятниц на карте может быть несколько, каждый из них может быть как из своей/дружественной команды,
        // так и из чужой команды,
        // застрявшие в пещере герои не могут ни тратить ром, ни получать его
        if (SubTurn.CannabisTurnCount == 0 &&
            ourTeam.RumBottles > 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null)
        {
            var fridays = Board.AllPirates
                .Where(x => x is { Type: PirateType.Friday, IsInHole: false });
            foreach (var friday in fridays)
            {
                // бутылку на Пятницу может потратить любой герой команды, кроме самого Пятницы
                // и миссионера в обычном состоянии, -
                // находящийся на той же клетке (без учета уровней) или на соседней клетке
                IEnumerable<Pirate> piratesNearFriday = ourTeam.Pirates
                    .Where(Board.CanSpendRumOnHero)
                    .Where(x => Board.Distance(x.Position.Position, friday.Position.Position) <= 1);
                foreach (var pirate in piratesNearFriday)
                {
                    rumOnHeroTargets.Add(AvailableMoveFactory.RumOnFridayMove(pirate.Position, friday.Position, friday.Id));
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
            usualTargets.AddRange(moves);
        }

        // бутылку на Пятницу или миссионера можно потратить, только если у команды есть обычные ходы:
        // бутылка тратится за ход один раз, поэтому после такого хода дополнительный ход
        // не должен оставаться с одними лишь ходами за бутылку
        if (usualTargets.Count > 0)
            targets.AddRange(rumOnHeroTargets);

        targets.AddRange(usualTargets);

        // покупка новой клетки за монету:
        // ход доступен в начале хода (не сабтёрн, не трава и не ход после использования рома на миссионере или Пятнице),
        // только если у команды есть другие ходы,
        // не более одного раза за игру для команды и для пары союзников,
        // всего за игру не более двух покупок,
        // у команды (или команды-союзника) есть монета на счету,
        // в колоде остались нераспределенные клетки
        // и на карте ещё есть закрытая клетка
        if (SubTurn.CannabisTurnCount == 0 &&
            SubTurn.RumBottleUsed == false &&
            NeedSubTurnPirate == null &&
            targets.Count > 0 &&
            BuyTileTurnCount < Constants.MaxBuyTilePerGame &&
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
                // открытые клетки, на которых ничего не лежит и никто не стоит,
                // неиспользованные клетки с ромом, Бен Ганном, Пятницей, миссионером и самолетом,
                // открытые с маяка, купить нельзя,
                // а также пещеру, если открытых пещер на карте ровно две и хотя бы на одной из них есть монеты или герои
                IEnumerable<Tile> buyTiles = Board.AllTiles(x =>
                    x.Type != TileType.Unknown &&
                    x.Type != TileType.Water &&
                    (x.Type != TileType.Hole || Board.CanBuyHole(x.Position)) &&
                    x.HasCoinsOnAnyLevel == false &&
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
            int existingMoveIndex = result.AvailableMoves.FindIndex(x => x == move);
            if (existingMoveIndex >= 0)
            {
                // прямой ход и ход через проходную клетку в одну клетку - это один ход,
                // но для запрета атак помним, что пройти можно и через проходную клетку
                if (move.ViaPassThrough)
                    result.AvailableMoves[existingMoveIndex] = move;
                continue;
            }

            result.AvailableMoves.Add(move);
            result.Actions.Add(availableMove.ActionList);
        }

        return result;
    }

    /// <summary>
    /// Конец игры
    /// </summary>
    public bool IsGameOver { get; private set; }

    /// <summary>
    /// Копия игры для поиска бота: та же позиция и счётчики, свои игроки-политики.
    /// Карта, команды, колода и рандом продублированы - настоящая игра не меняется.
    /// Игроки подставляются по индексу команды: нулевой игрок ходит за нулевую команду.
    /// null - состояние не задано для поиска или генератор карты не поддерживает копирование
    /// </summary>
    internal static Game? CloneForSearch(GameState state, IPlayer[] players)
    {
        var info = state.SearchInfo;
        if (info == null || state.Board.Generator is not RandomMapGenerator generator)
        {
            return null;
        }

        // команды клонируются первыми и наполняют карту пиратов:
        // один и тот же пират лежит и в команде, и на клетке карты
        var pirateClones = new Dictionary<Pirate, Pirate>();
        var teams = state.Board.Teams.Select(team => team.Copy(pirateClones)).ToArray();
        if (state.Board.DeadPirates != null)
        {
            foreach (var dead in state.Board.DeadPirates)
            {
                pirateClones.TryAdd(dead, dead with { });
            }
        }

        var clone = new Game(new GameRequest(state.Board.MapSize, generator.Copy(pirateClones), players, info.GameMode))
        {
            CoinsOnMap = info.CoinsOnMap,
            LostCoins = info.LostCoins,
            BuyTileTurnCount = info.BuyTileTurnCount,
            ExtraTurnPending = info.ExtraTurnPending,
            PrevSubTurnPosition = info.PrevSubTurnPosition,
            LastActionTurnNumber = info.LastActionTurnNumber,
            NeedSubTurnPirate = info.NeedSubTurnPirate != null
                ? pirateClones[info.NeedSubTurnPirate]
                : null
        };

        clone.Board.Teams = teams;
        clone.Board.DeadPirates = state.Board.DeadPirates?
            .Select(dead => pirateClones[dead])
            .ToList();

        // клетки карты - свои копии: в игре открытая клетка та же, что и в генераторе,
        // но для копии это не важно - при открытии клетка подставляется из генератора заново
        for (int x = 0; x < state.Board.MapSize; x++)
        {
            for (int y = 0; y < state.Board.MapSize; y++)
            {
                clone.Board.Map[x, y] = state.Board.Map[x, y].Copy(pirateClones);
            }
        }

        clone.TurnNumber = info.TurnNumber;
        clone._turnsWithoutMoves = info.TurnsWithoutMoves;
        clone.SubTurn.CopyFrom(info.SubTurn);

        return clone;
    }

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
    /// Сколько ходов подряд команды не могли сделать ход
    /// </summary>
    private int _turnsWithoutMoves;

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
        int teamId = pirate.TeamId;
        Board.Teams[teamId].Pirates = Board.Teams[teamId].Pirates.Where(x => x != pirate).ToArray();
        var tile = Board.Map[pirate.Position];
        tile.Pirates.Remove(pirate);

        Board.DeadPirates ??= [];
        Board.DeadPirates.Add(pirate);
    }

    /// <summary>
    /// Убрать с карты всех Пятниц и всех миссионеров в обычном состоянии
    /// среди заданных пиратов
    /// </summary>
    internal void KillFridaysAndNormalMissioners(IEnumerable<Pirate> pirates)
    {
        // список копируем - KillPirate меняет пиратов на клетке
        foreach (var pirate in pirates
                     .Where(x => x.Type == PirateType.Friday || x is { Type: PirateType.Missioner, IsFallen: false })
                     .ToList())
        {
            KillPirate(pirate);
        }
    }

    /// <summary>
    /// Проверка встречи миссионера в обычном состоянии и Пятницы:
    /// если после хода они оказались на одной клетке и на одном уровне,
    /// в том числе на одном корабле или после срабатывания клетки Карамба -
    /// на этом месте погибают все Пятницы и все миссионеры в обычном состоянии,
    /// кроме случая, когда они находятся в единственной открытой пещере
    /// </summary>
    private void CheckMissionerAndFriday()
    {
        // места, где после хода оказались рядом Пятница и миссионер в обычном состоянии
        List<TilePosition> meetingPositions = Board.AllPirates
            .GroupBy(x => x.Position)
            .Where(group => group.Any(x => x.Type == PirateType.Friday) &&
                            group.Any(x => x is { Type: PirateType.Missioner, IsFallen: false }))
            .Select(group => group.Key)
            .ToList();
        foreach (var position in meetingPositions)
        {
            // в единственной открытой пещере герои не атакуют друг друга
            if (Board.IsSingleOpenHole(position.Position))
            {
                continue;
            }

            KillFridaysAndNormalMissioners(Board.Map[position].Pirates);
        }
    }

    /// <summary>
    /// Миссионер спился/сорвался после первого использования рома
    /// </summary>
    public void SetMissionerFallen(Pirate pirate)
    {
        pirate.IsFallen = true;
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

        // закончились пираты: все застряли в пещерах или ловушках,
        // при этом ни одна команда не может уйти из ловушки за бутылку рома
        if (Board.AllPirates.All(p => p.IsDisable) && CanLeaveTrapWithRumBottle() == false)
        {
            return (true, "конца всех пиратов");
        }

        // два полных круга подряд ни одна команда не могла сделать ход
        if (_turnsWithoutMoves >= 2 * _players.Length)
        {
            return (true, "отсутствия ходов");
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
    /// на карте нет живого Пятницы и клетки, из которой он ещё может появиться
    /// </summary>
    private int GetInaccessibleCannibalCoins()
    {
        if (FridayTileExists == false && FridayIsActive == false)
        {
            return Board.AllTiles(x => x.Type == TileType.Cannibal)
                .Sum(x => x.Coins + x.BigCoins * Constants.BigCoinValue);
        }

        return 0;
    }

    /// <summary>
    /// Может ли какая-нибудь команда уйти из ловушки за бутылку рома -
    /// условия те же, что при подготовке ходов за бутылку в GetAvailableMoves
    /// </summary>
    private bool CanLeaveTrapWithRumBottle() =>
        Board.Teams.Any(team => team.RumBottles > 0 &&
                                team.Pirates.Any(p => p.IsInTrap &&
                                                      p.Type != PirateType.Friday &&
                                                      p is not { Type: PirateType.Missioner, IsFallen: false }));
}
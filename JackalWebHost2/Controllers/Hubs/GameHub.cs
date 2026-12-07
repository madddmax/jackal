using Jackal.Core;
using Jackal.Core.MapGenerator.TilesPack;
using JackalWebHost2.Controllers.Models;
using JackalWebHost2.Controllers.Models.Game;
using JackalWebHost2.Controllers.Models.Services;
using JackalWebHost2.Data.Entities;
using JackalWebHost2.Data.Interfaces;
using JackalWebHost2.Infrastructure;
using JackalWebHost2.Infrastructure.Auth;
using JackalWebHost2.Interfaces;
using JackalWebHost2.Models;
using JackalWebHost2.Models.Map;
using JackalWebHost2.Services;
using Microsoft.AspNetCore.SignalR;

namespace JackalWebHost2.Controllers.Hubs;

[FastAuth]
public class GameHub : Hub
{
    private const string CALLBACK_NOTIFY = "Notify";
    private const string CALLBACK_LOAD_GAME_DATA = "LoadGameData";
    private const string CALLBACK_GET_START_DATA = "GetStartData";
    private const string CALLBACK_GET_MOVE_CHANGES = "GetMoveChanges";
    private const string CALLBACK_GET_ACTIVE_GAMES = "GetActiveGames";
    private const string CALLBACK_GET_USERS_ONLINE = "GetUsersOnline";

    private const string CALLBACK_GET_NET_GAME_DATA = "GetNetGameData";
    private const string CALLBACK_GET_ACTIVE_NET_GAMES = "GetActiveNetGames";

    private readonly IGameService _gameService;
    private readonly IStateRepository<Game> _gameStateRepository;
    private readonly IStateRepository<NetGameSettings> _netgameStateRepository;
    private readonly IUsersOnlineService _usersOnlineService;
    private readonly ISecretMapsService _secretMapsService;
    private readonly ILogger<GameHub> _logger;
    private readonly Random _random;


    public GameHub(
        IGameService gameService, 
        IStateRepository<Game> gameStateRepository,
        IStateRepository<NetGameSettings> netgameStateRepository,
        IUsersOnlineService usersOnlineService,
        ISecretMapsService secretMapsService,
        ILogger<GameHub> logger)
    {
        _gameService = gameService;
        _gameStateRepository = gameStateRepository;
        _netgameStateRepository = netgameStateRepository;
        _usersOnlineService = usersOnlineService;
        _secretMapsService = secretMapsService;
        _logger = logger;
        _random = new Random(DateTime.Now.Millisecond);
    }

    public override async Task OnConnectedAsync()
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        await Clients.Caller.SendAsync(CALLBACK_NOTIFY, $"{user.Login} вошел в игру");
        await Clients.Caller.SendAsync(CALLBACK_GET_ACTIVE_GAMES, new AllActiveGamesResponse
        {
            GamesEntries = _gameStateRepository.GetEntries().Select(ToActiveGame).ToList()
        });
        await Clients.Caller.SendAsync(CALLBACK_GET_ACTIVE_NET_GAMES, new AllActiveGamesResponse
        {
            GamesEntries = _netgameStateRepository.GetEntries().Select(ToActiveGame).ToList()
        });
        await Clients.All.SendAsync(CALLBACK_GET_USERS_ONLINE, new UsersOnlineResponse(
            Users:  _usersOnlineService.AddUser(user.Id)
        ));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        await Clients.Others.SendAsync(CALLBACK_NOTIFY, $"{user.Login} покинул игру");
        await Clients.All.SendAsync(CALLBACK_GET_USERS_ONLINE, new UsersOnlineResponse(
            Users: _usersOnlineService.RemoveUser(user.Id)
        ));
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// Загрузка существующей игры
    /// </summary>
    public async Task Load(LoadGameRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var result = await _gameService.LoadGame(user.Id, request.GameId);

        await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(result.GameId));
        await Clients.Caller.SendAsync(CALLBACK_LOAD_GAME_DATA, new LoadGameResponse
        {
            GameId = result.GameId,
            GameMode = result.GameMode,
            TilesPackName = result.TilesPackName,
            Pirates = result.Pirates,
            Map = result.Map,
            MapId = result.MapId,
            SecretMapId = result.SecretMapId,
            Stats = result.Statistics,
            Teams = result.Teams,
            TeamScores = result.TeamScores,
            Moves = result.Moves
        });

        await PlayAutoTurns(user.Id, result.GameId, result.Statistics, result.Moves);
    }

    /// <summary>
    /// Старт новой игры
    /// </summary>
    public async Task Start(StartGameRequest request)
    {
        
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var startGameModel = new StartGameModel { Settings = request.Settings };
        var result = await _gameService.StartGame(user, startGameModel);

        await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(result.GameId));
        await Clients.Group(GetGroupName(result.GameId)).SendAsync(CALLBACK_GET_START_DATA, new StartGameResponse
        {
            GameId = result.GameId,
            GameMode = result.GameMode,
            TilesPackName = TilesPackFactory.CheckName(request.Settings.TilesPackName),
            Pirates = result.Pirates,
            Map = result.Map,
            MapId = result.MapId,
            Stats = result.Statistics,
            Teams = result.Teams,
            TeamScores = result.TeamScores,
            Moves = result.Moves
        });

        await Clients.All.SendAsync(CALLBACK_GET_ACTIVE_GAMES, new AllActiveGamesResponse
        {
            GamesEntries = _gameStateRepository.GetEntries().Select(ToActiveGame).ToList()
        });
        _gameStateRepository.ResetChanges();

        await PlayAutoTurns(user.Id, result.GameId, result.Statistics, result.Moves);
    }

    /// <summary>
    /// Старт новой игры
    /// </summary>
    public async Task StartPublic(NetGameRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var netGame = _netgameStateRepository.GetObject(request.Id);
        if (netGame?.CreatorId != user.Id) return;

        // с секретной картой публичная игра начинается только на той карте, что была в лобби:
        // создатель не может подменить её номером в момент старта
        var secretMapNumber = netGame.SecretMapNumber;
        if (secretMapNumber.HasValue)
        {
            request.Settings.MapId = secretMapNumber.Value;
            request.Settings.SecretMapId = null;
        }

        var startGameModel = new StartGameModel { Settings = request.Settings };
        var result = await _gameService.StartGame(user, startGameModel);

        // номер секретной карты скрыт от клиентов до конца партии
        if (secretMapNumber.HasValue)
        {
            _secretMapsService.Add(result.GameId, SecretMapUtils.Create(netGame.Id, netGame.SecretMapVersion));
        }

        netGame.GameId = result.GameId;
        _netgameStateRepository.UpdateObject(netGame.Id, netGame);

        await Clients.Group(GetNetGroupName(netGame.Id)).SendAsync(CALLBACK_GET_NET_GAME_DATA, ToNetGameResponse(netGame, result.GameId));

        // скрываем завершённую сетевую игру
        await Clients.All.SendAsync(CALLBACK_GET_ACTIVE_NET_GAMES, new AllActiveGamesResponse
        {
            GamesEntries = _netgameStateRepository.GetEntries().Select(ToActiveGame).ToList()
        });
        _netgameStateRepository.ResetChanges();

        // показываем новую публичную игру
        await Clients.All.SendAsync(CALLBACK_GET_ACTIVE_GAMES, new AllActiveGamesResponse
        {
            GamesEntries = _gameStateRepository.GetEntries().Select(ToActiveGame).ToList()
        });
        _gameStateRepository.ResetChanges();
    }
    
    /// <summary>
    /// Ход игры
    /// </summary>
    public async Task Move(TurnGameRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var turnGameModel = new TurnGameModel
        {
            GameId = request.GameId,
            MoveNum = request.MoveNum,
            PirateId = request.PirateId,
            TurnNumber = request.TurnNumber
        };
        var result = await _gameService.MakeGameTurn(user.Id, turnGameModel);

        await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(request.GameId));
        await Clients.Group(GetGroupName(request.GameId)).SendAsync(CALLBACK_GET_MOVE_CHANGES, new TurnGameResponse
        {
            GameId = request.GameId,
            PirateChanges = result.PirateChanges,
            Changes = result.Changes,
            Stats = result.Statistics,
            TeamScores = result.TeamScores,
            MapId = result.MapId,
            Moves = result.Moves
        });
        
        await PlayAutoTurns(user.Id, request.GameId, result.Statistics, result.Moves);
    }

    /// <summary>
    /// Автоматические ходы после отправки состояния партии:
    /// ходы роботов и ходы игроков, у которых нет доступных ходов
    /// </summary>
    private async Task PlayAutoTurns(long userId, long gameId, GameStatistics statistics, List<DrawMove> moves)
    {
        try
        {
            while (!statistics.IsGameOver && moves.Count == 0)
            {
                var result = await _gameService.MakeGameTurn(userId, new TurnGameModel { GameId = gameId });

                await Clients.Group(GetGroupName(gameId)).SendAsync(CALLBACK_GET_MOVE_CHANGES, new TurnGameResponse
                {
                    GameId = gameId,
                    PirateChanges = result.PirateChanges,
                    Changes = result.Changes,
                    Stats = result.Statistics,
                    TeamScores = result.TeamScores,
                    MapId = result.MapId,
                    Moves = result.Moves
                });

                statistics = result.Statistics;
                moves = result.Moves;
            }
        }
        catch (Exception ex)
        {
            // ход или загрузка партии, из-за которых выполнены автоматические ходы, уже применены и отправлены:
            // сбой в них не должен возвращать клиенту ошибку - игрок решит, что его ход не принят
            _logger.LogError(ex, "Automatic turns failed in game {GameId}", gameId);
        }
    }


    /// <summary>
    /// Старт новой сетевой игры
    /// </summary>
    public async Task NetStart(NetGameRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        // код секретной карты относится к уже созданной публичной игре
        if (request.Settings.SecretMapId != null) return;

        var netGame = new NetGameSettings(user)
        {
            Id = _random.NextInt64(1, 100_000_000),
            Settings = request.Settings
        };
        _netgameStateRepository.CreateObject(user, netGame.Id, netGame, netGame.Users);

        await Groups.AddToGroupAsync(Context.ConnectionId, GetNetGroupName(netGame.Id));
        await Clients.Group(GetNetGroupName(netGame.Id)).SendAsync(CALLBACK_GET_NET_GAME_DATA, ToNetGameResponse(netGame));

        await Clients.All.SendAsync(CALLBACK_GET_ACTIVE_NET_GAMES, new AllActiveGamesResponse
        {
            GamesEntries = _netgameStateRepository.GetEntries().Select(ToActiveGame).ToList()
        });
        _netgameStateRepository.ResetChanges();
    }


    /// <summary>
    /// Изменение сетевой игры
    /// </summary>
    public async Task NetUpdate(NetGameRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var netGame = _netgameStateRepository.GetObject(request.Id);
        if (netGame?.CreatorId != user.Id) return;

        // код секретной карты действует только в своей публичной игре и только текущий: чужой или устаревший не принимаем
        var secretMapId = request.Settings.SecretMapId;
        if (secretMapId != null && secretMapId != netGame.Settings.SecretMapId) return;

        if (secretMapId != null)
        {
            // с кодом секретной карты номер карты не используется
            request.Settings.MapId = null;
        }
        else
        {
            // вернулись к обычному коду карты - карта больше не секретная
            netGame.SecretMapNumber = null;
        }

        netGame.Settings = request.Settings;
        _netgameStateRepository.UpdateObject(netGame.Id, netGame);

        await Clients.Group(GetNetGroupName(netGame.Id)).SendAsync(CALLBACK_GET_NET_GAME_DATA, ToNetGameResponse(netGame));
     }

    /// <summary>
    /// Секретная карта публичной игры: номер карты генерирует сервер, участники видят только код карты;
    /// каждое обращение задаёт новую карту
    /// </summary>
    public async Task NetSecret(NetUserRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var netGame = _netgameStateRepository.GetObject(request.Id);
        if (netGame == null || netGame.IsCompleted || netGame.CreatorId != user.Id) return;

        netGame.SecretMapVersion++;
        netGame.SecretMapNumber = SecureRandom.Next();
        netGame.Settings.MapId = null;
        netGame.Settings.SecretMapId = SecretMapUtils.Create(netGame.Id, netGame.SecretMapVersion);
        _netgameStateRepository.UpdateObject(netGame.Id, netGame);

        await Clients.Group(GetNetGroupName(netGame.Id)).SendAsync(CALLBACK_GET_NET_GAME_DATA, ToNetGameResponse(netGame));
    }

    /// <summary>
    /// Присоединиться к сетевой игре
    /// </summary>
    public async Task NetJoin(NetUserRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var netGame = _netgameStateRepository.GetObject(request.Id);
        if (netGame == null) return;

        netGame.Users.Add(user);
        _netgameStateRepository.UpdateObject(netGame.Id, netGame, netGame.Users);

        await Groups.AddToGroupAsync(Context.ConnectionId, GetNetGroupName(netGame.Id));
        await Clients.Group(GetNetGroupName(netGame.Id)).SendAsync(CALLBACK_GET_NET_GAME_DATA, ToNetGameResponse(netGame));
    }

    /// <summary>
    /// Покинуть сетевую игру
    /// </summary>
    public async Task NetLeave(NetUserRequest request)
    {
        var user = FastAuthJwtBearerHelper.ExtractUser(Context.User);
        var netGame = _netgameStateRepository.GetObject(request.Id);
        if (netGame == null) return;

        netGame.Users.Remove(user);
        _netgameStateRepository.UpdateObject(netGame.Id, netGame, netGame.Users);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetNetGroupName(netGame.Id));
        await Clients.Group(GetNetGroupName(netGame.Id)).SendAsync(CALLBACK_GET_NET_GAME_DATA, ToNetGameResponse(netGame));
    }

    private string GetNetGroupName(long netGameId)
    {
        return $"netgrp{netGameId}";
    }

    private string GetGroupName(long gameId)
    {
        return $"grp{gameId}";
    }

    private ActiveGameInfo ToActiveGame(CacheEntry entry)
    {
        return new ActiveGameInfo
        {
            GameId = entry.ObjectId,
            Creator = entry.Creator,
            Players = entry.Players,
            TimeStamp = entry.TimeStamp
        };
    }

    private NetGameResponse ToNetGameResponse(NetGameSettings netGame, long? gameId = null)
    {
        return new NetGameResponse
        {
            Id = netGame.Id,
            CreatorId = netGame.CreatorId,
            GameId = gameId,
            Settings = netGame.Settings,
            Viewers = netGame.Users.Select(it => it.Id).ToArray(),
            Users = netGame.Users
        };
    }
}
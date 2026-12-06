using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using JackalWebHost2.Controllers.Models.Map;
using JackalWebHost2.Data.Interfaces;
using JackalWebHost2.Exceptions;
using JackalWebHost2.Models;
using JackalWebHost2.Models.Map;

namespace JackalWebHost2.Services;

public class MapService : IMapService
{
    private readonly IStateRepository<NetGameSettings> _netgameStateRepository;

    public MapService(IStateRepository<NetGameSettings> netgameStateRepository)
    {
        _netgameStateRepository = netgameStateRepository;
    }

    public List<CheckLandingResult> CheckLanding(CheckLandingRequest request)
    {
        var mapId = int.TryParse(request.MapId, out var mapNumber)
            ? mapNumber
            : GetSecretMapNumber(request.MapId!);

        var mapGenerator = new RandomMapGenerator(mapId, request.MapSize, request.TilesPackName);
        
        var downLanding = new CheckLandingResult(MapPositionId.Down);
        var leftLanding = new CheckLandingResult(MapPositionId.Left);
        var upLanding = new CheckLandingResult(MapPositionId.Up);
        var rightLanding = new CheckLandingResult(MapPositionId.Right);
        
        for (int i = 2; i <= request.MapSize - 3; i++)
        {
            var downTile = mapGenerator.GetNext(new Position(i, 1));
            SetLandingResult(downLanding, downTile);
            
            var leftTile = mapGenerator.GetNext(new Position(1, i));
            SetLandingResult(leftLanding, leftTile);
            
            var upTile = mapGenerator.GetNext(new Position(i, request.MapSize - 2));
            SetLandingResult(upLanding, upTile);
            
            var rightTile = mapGenerator.GetNext(new Position(request.MapSize - 2, i));
            SetLandingResult(rightLanding, rightTile);
        }

        // порядок возврата на фронт: по возрастанию MapPositionId
        var landingResults = new List<CheckLandingResult>
        {
            downLanding, leftLanding, upLanding, rightLanding
        };

        foreach (var landing in landingResults)
        {
            SetLandingDifficulty(landing, request.MapSize - 4);
        }

        return landingResults;
    }

    // номер секретной карты знает только сервер: по коду карты берём его из его публичной игры
    private int GetSecretMapNumber(string secretMapId)
    {
        SecretMapUtils.TryParseNetGameId(secretMapId, out var netGameId);
        var netGame = _netgameStateRepository.GetObject(netGameId);
        return netGame?.SecretMapNumber ?? throw new SecretMapNotFoundException();
    }

    private static void SetLandingResult(CheckLandingResult landing, Tile tile)
    {
        landing.Coins += tile.CoinsCount();
        landing.Coins += tile.BigCoinsCount() * Constants.BigCoinValue;
        landing.Cannibals += tile.Type == TileType.Cannibal ? 1 : 0;
    }

    private static void SetLandingDifficulty(CheckLandingResult landing, int landSize)
    {
        switch (landSize)
        {
            case 1:
            case 3:
                if (landing.Cannibals > 0)
                {
                    landing.Difficulty = DifficultyLevel.Hard;
                }
                else if (landing.Coins == 0)
                {
                    landing.Difficulty = DifficultyLevel.Medium;
                }
                else
                {
                    landing.Difficulty = DifficultyLevel.Easy;
                }

                break;
            default:
                if (landing is { Cannibals: > 1, Coins: < 10 })
                {
                    landing.Difficulty = DifficultyLevel.Hard;
                }
                else if (landing.Cannibals > 1 ||
                         landing is { Cannibals: > 0, Coins: < 10 })
                {
                    landing.Difficulty = DifficultyLevel.Medium;
                }
                else
                {
                    landing.Difficulty = DifficultyLevel.Easy;
                }

                break;
        }
    }
}
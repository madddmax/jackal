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
        
        var landingResults = new CheckLandingResult[] {
            new CheckLandingResult(MapPositionId.Down),
            new CheckLandingResult(MapPositionId.Left),
            new CheckLandingResult(MapPositionId.Up),
            new CheckLandingResult(MapPositionId.Right)
        };

        CellsChecking(mapGenerator, landingResults, 2, request.MapSize - 3);
        CellsChecking(mapGenerator, landingResults, 3, request.MapSize - 4);

        foreach (var landing in landingResults)
        {
            SetLandingDifficulty(landing, request.MapSize - 4);
        }

        return landingResults.ToList();
    }

    private void CellsChecking(RandomMapGenerator mapGenerator, CheckLandingResult[] result, int start, int end)
    {
        int minPos = start - 1;
        int maxPos = end + 1;

        for (int i = start; i <= end; i++)
        {
            var downTile = mapGenerator.GetNext(new Position(i, minPos));
            SetLandingResult(result[0], downTile);

            var leftTile = mapGenerator.GetNext(new Position(minPos, i));
            SetLandingResult(result[1], leftTile);

            var upTile = mapGenerator.GetNext(new Position(i, maxPos));
            SetLandingResult(result[2], upTile);

            var rightTile = mapGenerator.GetNext(new Position(maxPos, i));
            SetLandingResult(result[3], rightTile);
        }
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
        landing.DifficultyPoints += CalcDifficultyPoints(tile);
    }
    private static int CalcDifficultyPoints(Tile tile) =>
        tile.Type switch
        {
            TileType.Spinning => -tile.SpinningCount,
            TileType.Cannibal => -5,
            TileType.Cannon => -5,
            TileType.Crocodile => -1,
            TileType.Trap => -1,
            TileType.RumBarrel => -1,
            TileType.Coin => tile.CoinsCount(),
            TileType.BigCoin => tile.BigCoinsCount() * Constants.BigCoinValue,
            TileType.RespawnFort => 5,
            TileType.Friday => 3,
            TileType.Missioner => 3,
            TileType.Lighthouse => 3,
            TileType.BenGunn => 3,
            TileType.Hole => 3,
            TileType.Horse => 3,
            TileType.RumBottle => tile.RumBottlesCount(),
            TileType.Arrow => tile.ArrowsCount() == 1 ? -1 : tile.ArrowsCount() - 1,
            TileType.Ice => 1,
            TileType.Airplane => 1,
            TileType.Quake => 1,
            TileType.Fort => 0,
            TileType.Caramba => 0,
            TileType.Jungle => 0,
            TileType.Balloon => 0,
            TileType.Cannabis => 0,
            _ => 0
        };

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
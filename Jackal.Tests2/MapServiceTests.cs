using System.Collections.Generic;
using System.Linq;
using Jackal.Core.MapGenerator.TilesPack;
using JackalWebHost2.Controllers.Models.Map;
using JackalWebHost2.Controllers.V1;
using JackalWebHost2.Data.Repositories;
using JackalWebHost2.Exceptions;
using JackalWebHost2.Models;
using JackalWebHost2.Models.Map;
using JackalWebHost2.Services;
using Xunit;

namespace Jackal.Tests2;

public class MapServiceTests
{
    [Fact]
    public void CheckLanding_MatchesGeneratedMap_ForAllSizesAndPacks()
    {
        var levels = new HashSet<DifficultyLevel>();

        var sizeExpectations = new Dictionary<int, List<CheckLandingResult>>
        {
            [5] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Medium, DifficultyPoints = -1 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 1 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Medium, DifficultyPoints = 1 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Medium, DifficultyPoints = -1 }
            },
            [7] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Medium, DifficultyPoints = -1 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Medium, DifficultyPoints = 3 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 2 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -1 }
            },
            [9] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -6 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 7 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 3, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -2 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 5, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 1 }
            },
            [11] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 2 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 4 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -5 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 0 }
            },
            [13] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 2, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -3 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -1 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 7, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 13 },
                new(MapPositionId.Right) { Cannibals = 1, Coins = 1, Difficulty = DifficultyLevel.Medium, DifficultyPoints = -2 }
            }
        };

        foreach (var mapId in new[] { 25 })
        {
            foreach (var mapSize in new[] { 5, 7, 9, 11, 13 })
            {
                AssertLandingMatchesMap(levels, mapId, mapSize, TilesPackFactory.Extended, sizeExpectations[mapSize]);
            }
        }

        var packExpectations = new Dictionary<string, List<CheckLandingResult>>
        {
            [TilesPackFactory.Basic] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 6 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 3, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 1 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 5, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -1 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 3 }
            },
            [TilesPackFactory.BasicExpansion] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 1 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 6 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 9, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 13 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 0 }
            },
            [TilesPackFactory.TreasuryIsland] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 2, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 2 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 0 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 3, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 4 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -4 }
            },
            [TilesPackFactory.Fast] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 3, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 11 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 5 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 0 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 7 }
            },
            [TilesPackFactory.Imbalance] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 2, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 5 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 9 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 5, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 11 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = -3 }
            },
            [TilesPackFactory.AllGold] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 9, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 9 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 11, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 11 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 7, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 7 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 13, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 13 }
            },
            [TilesPackFactory.Testing] = new List<CheckLandingResult>
            {
                new(MapPositionId.Down) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 8 },
                new(MapPositionId.Left) { Cannibals = 0, Coins = 1, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 5 },
                new(MapPositionId.Up) { Cannibals = 0, Coins = 4, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 10 },
                new(MapPositionId.Right) { Cannibals = 0, Coins = 0, Difficulty = DifficultyLevel.Easy, DifficultyPoints = 2 }
            }
        };

        string[] packs =
        [
            TilesPackFactory.Basic, TilesPackFactory.BasicExpansion, TilesPackFactory.TreasuryIsland,
            TilesPackFactory.Fast, TilesPackFactory.Imbalance, TilesPackFactory.AllGold,
            TilesPackFactory.Testing
        ];
        foreach (var pack in packs)
        {
            AssertLandingMatchesMap(levels, 1, 9, pack, packExpectations[pack]);
        }

        Assert.Equal(new[] { DifficultyLevel.Easy, DifficultyLevel.Medium }, levels.Order());
    }

    [Fact]
    public void CheckLanding_SecretMapCode_UsesSecretMapNumber()
    {
        var repository = new StateRepositoryInMemory<NetGameSettings>();
        var user = new User { Id = 1, Login = "test", Rank = "" };
        repository.CreateObject(user, 42, new NetGameSettings
        {
            SecretMapNumber = 12345,
            SecretMapVersion = 2
        });
        var service = new MapService(repository);

        var regular = service.CheckLanding(new CheckLandingRequest
        {
            MapId = "12345",
            MapSize = 9,
            TilesPackName = TilesPackFactory.Extended
        });
        var secret = service.CheckLanding(new CheckLandingRequest
        {
            MapId = SecretMapUtils.Create(42, 2),
            MapSize = 9,
            TilesPackName = TilesPackFactory.Extended
        });

        Assert.Equal(
            regular.Select(x => (x.Position, x.Difficulty, x.Coins, x.Cannibals, x.DifficultyPoints)),
            secret.Select(x => (x.Position, x.Difficulty, x.Coins, x.Cannibals, x.DifficultyPoints)));
    }

    [Fact]
    public void CheckLanding_UnknownSecretMap_Throws()
    {
        var service = new MapService(new StateRepositoryInMemory<NetGameSettings>());

        Assert.Throws<SecretMapNotFoundException>(() => service.CheckLanding(new CheckLandingRequest
        {
            MapId = SecretMapUtils.Create(42, 1),
            MapSize = 9,
            TilesPackName = TilesPackFactory.Extended
        }));
    }

    [Fact]
    public void CheckLanding_SecretGameWithoutMapNumber_Throws()
    {
        var repository = new StateRepositoryInMemory<NetGameSettings>();
        var user = new User { Id = 1, Login = "test", Rank = "" };
        repository.CreateObject(user, 42, new NetGameSettings());
        var service = new MapService(repository);

        Assert.Throws<SecretMapNotFoundException>(() => service.CheckLanding(new CheckLandingRequest
        {
            MapId = SecretMapUtils.Create(42, 1),
            MapSize = 9,
            TilesPackName = TilesPackFactory.Extended
        }));
    }

    [Fact]
    public void MapController_CheckLanding_ReturnsDifficultyPoints()
    {
        var service = new MapService(new StateRepositoryInMemory<NetGameSettings>());
        var controller = new MapController(service, null!);
        var expected = service.CheckLanding(new CheckLandingRequest
        {
            MapId = "1",
            MapSize = 9,
            TilesPackName = TilesPackFactory.Extended
        });

        var response = controller.CheckLanding(new CheckLandingRequest
        {
            MapId = "1",
            MapSize = 9,
            TilesPackName = TilesPackFactory.Extended
        });

        Assert.Equal(
            expected.Select(x => (x.Position, x.Difficulty, x.DifficultyPoints)),
            response.Select(x => (x.Position, x.Difficulty, x.DifficultyPoints)));
    }

    private static void AssertLandingMatchesMap(
        HashSet<DifficultyLevel> levels,
        int mapId,
        int mapSize,
        string tilesPackName,
        List<CheckLandingResult> expected)
    {
        var service = new MapService(new StateRepositoryInMemory<NetGameSettings>());
        var actual = service.CheckLanding(new CheckLandingRequest
        {
            MapId = mapId.ToString(),
            MapSize = mapSize,
            TilesPackName = tilesPackName
        });

        Assert.Equal(4, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            var exp = expected[i];
            var act = actual[i];
            Assert.Equal(exp.Position, act.Position);
            Assert.Equal(exp.Difficulty, act.Difficulty);
            Assert.Equal(exp.Coins, act.Coins);
            Assert.Equal(exp.Cannibals, act.Cannibals);
            Assert.Equal(exp.DifficultyPoints, act.DifficultyPoints);
            levels.Add(act.Difficulty);
        }
    }

}

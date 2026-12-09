using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.TileTests;

/// <summary>
/// Конь: с заранее открытого коня в воду можно попасть только на свой корабль,
/// с только что открытого коня, когда безопасных прыжков нет, остаются нырок в воду,
/// прыжок на чужой корабль и клетка с ромом для миссионера
/// </summary>
public class HorseTests
{
    private const int OwnTeamId = 0;
    private const int EnemyTeamId = 1;

    /// <summary>
    /// Клетки воды, в которые ведут прыжки коня с клетки высадки (2, 1) на карте 5x5
    /// </summary>
    private static readonly TilePosition[] WaterAroundLandingHorse =
    [
        new(0, 2), new(1, 3), new(3, 3), new(4, 2)
    ];

    /// <summary>
    /// Игра 5x5 с конём на клетке высадки: все четыре прыжка с него ведут в воду
    /// </summary>
    private static TestGame CreateGameWithHorseOnLanding()
    {
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Horse());
        return new TestGame(map);
    }

    /// <summary>
    /// Игра 5x5 с конём на клетке высадки и противниками в воде вокруг него:
    /// в клетке (0, 2) - пират противника типа firstEnemyType, в остальных - otherEnemiesType
    /// </summary>
    private static TestGame CreateGameWithHorseOnLandingAndEnemiesInWater(
        PirateType firstEnemyType, PirateType otherEnemiesType)
    {
        var game = CreateGameWithHorseOnLanding();
        game.AddEnemyTeamAndPirate(WaterAroundLandingHorse[0], type: firstEnemyType);
        foreach (var position in WaterAroundLandingHorse.Skip(1))
        {
            game.AddEnemyPirate(position, otherEnemiesType);
        }

        return game;
    }

    /// <summary>
    /// Игра 7x7: миссионер команды стоит на (3, 1) рядом с закрытым конём на (3, 2).
    /// Прыжки коня ведут на клетку с ромом (1, 3), на три клетки с обычными пиратами противника
    /// и в четыре клетки воды, где тоже стоят обычные пираты противника, -
    /// кроме клетки воды (1, 1), если свободна вода
    /// </summary>
    private static TestGame CreateGameWithMissionerNearHorse(
        TileParams rumTile, out Pirate missioner, bool waterIsFree = false)
    {
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 2)] = TileParams.Horse(),
            [new Position(1, 3)] = rumTile,
        }, []);
        var game = new TestGame(map, 7);
        game.Board.OpenTile(new Position(1, 3));
        game.Board.OpenTile(new Position(3, 1));
        game.Board.OpenTile(new Position(2, 4));
        game.Board.OpenTile(new Position(4, 4));
        game.Board.OpenTile(new Position(5, 3));

        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        game.AddEnemyPirate(new TilePosition(4, 4));
        game.AddEnemyPirate(new TilePosition(5, 3));
        game.AddEnemyPirate(new TilePosition(2, 0));
        game.AddEnemyPirate(new TilePosition(4, 0));
        game.AddEnemyPirate(new TilePosition(5, 1));
        if (!waterIsFree)
        {
            game.AddEnemyPirate(new TilePosition(1, 1));
        }

        game.AddOwnTeamPirate(new TilePosition(3, 1), PirateType.Missioner);
        missioner = game.Board.Teams[OwnTeamId].Pirates.Single(p => p.Type == PirateType.Missioner);
        return game;
    }

    /// <summary>
    /// Добавить героя команды на корабль (обычный пират там уже есть)
    /// </summary>
    private static Pirate AddHeroOnShip(TestGame game, PirateType heroType)
    {
        if (heroType != PirateType.Usual)
        {
            game.AddOwnTeamPirate(new TilePosition(2, 0), heroType);
        }

        return game.Board.Teams[OwnTeamId].Pirates.Single(p => p.Type == heroType);
    }

    /// <summary>
    /// Пираты противника, с которыми герой не умеет драться в воде:
    /// у обычного пирата это миссионеры в обычном состоянии, у Пятницы и миссионера - обычные пираты
    /// </summary>
    private static PirateType EnemiesHeroCannotBeatInWater(PirateType heroType) =>
        heroType == PirateType.Usual ? PirateType.Missioner : PirateType.Usual;

    [Theory]
    [InlineData(PirateType.Usual)]
    [InlineData(PirateType.Friday)]
    [InlineData(PirateType.Missioner)]
    public void HeroLandsOnHorseWithWaterOnly_GetAvailableMoves_ReturnWaterDivesOnly(PirateType heroType)
    {
        // Arrange - конь на клетке высадки, все четыре прыжка с него ведут в пустую воду
        var game = CreateGameWithHorseOnLanding();
        var hero = AddHeroOnShip(game, heroType);

        // Act - герой высаживается с корабля и открывает коня
        game.Turn(0, hero.Id);
        var moves = game.GetAvailableMoves();

        // Assert - безопасных прыжков нет, доступны только вынужденные нырки в воду
        Assert.Equal(4, moves.Count);
        Assert.All(moves, m => Assert.Equal(new TilePosition(2, 1), m.From));
        Assert.Equivalent(WaterAroundLandingHorse, moves.Select(m => m.To));
        Assert.Equal(0, game.TurnNumber);

        // Act - ныряем
        game.SetMoveAndTurn(0, 2);

        // Assert - герой плывёт, продолжения хода нет
        Assert.Equal(new TilePosition(0, 2), hero.Position);
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void LandingOpensHorseWithWaterOnly_DiveWithCoin_Turn_CoinDrowns()
    {
        // Arrange - конь на клетке высадки открыт, на нём лежит монета
        var game = CreateGameWithHorseOnLanding();
        game.Turn();
        game.AddCoin(new TilePosition(2, 1));
        var pirate = game.Board.Teams[OwnTeamId].Pirates.Single();

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - в воду можно нырнуть и с монетой
        Assert.Equal(8, moves.Count);
        Assert.Equal(4, moves.Count(m => m.WithCoin));

        // Act - ныряем с монетой
        game.SetMoveAndTurn(0, 2, withCoin: true);

        // Assert - монета утонула
        Assert.Equal(new TilePosition(0, 2), pirate.Position);
        Assert.Equal(0, game.Board.Map[2, 1].Coins);
    }

    [Fact]
    public void OpenHorseWithLandJumps_GetAvailableMoves_ReturnLandJumpsOnly()
    {
        // Arrange - карта 7x7: конь открывается шагом с клетки высадки,
        // четыре прыжка с него ведут на сушу, ещё четыре - в воду
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 2), TileParams.Horse());
        var game = new TestGame(map, 7);

        // Act - высадка с корабля и шаг вверх, открывающий коня
        game.SetMoveAndTurn(3, 1);
        game.SetMoveAndTurn(3, 2);
        var moves = game.GetAvailableMoves();

        // Assert - пока есть прыжки на землю, нырок в воду не предлагается
        Assert.Equal(4, moves.Count);
        Assert.All(moves, m => Assert.Equal(new TilePosition(3, 2), m.From));
        Assert.Equivalent(new[]
            {
                new TilePosition(1, 3), new TilePosition(2, 4), new TilePosition(4, 4), new TilePosition(5, 3)
            },
            moves.Select(m => m.To));
    }

    [Fact]
    public void OpenHorseWithEnemyShipAndWater_JumpToEnemyShip_Turn_PirateDies()
    {
        // Arrange - карта 7x7: конь открывается шагом с (2, 3),
        // прыжки на сушу закрыты фортами противника, в досягаемости вода и чужой корабль
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 4)] = TileParams.Horse(),
            [new Position(1, 2)] = TileParams.Fort(),
            [new Position(3, 2)] = TileParams.Fort(),
            [new Position(4, 3)] = TileParams.Fort(),
            [new Position(4, 5)] = TileParams.Fort(),
        }, []);
        var game = new TestGame(map, 7);
        game.Board.OpenTile(new Position(2, 3));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Usual);
        var pirate = game.Board.Teams[OwnTeamId].Pirates.Single(p => p.Position == new TilePosition(2, 3));

        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(3, 2));
        game.Board.OpenTile(new Position(4, 3));
        game.Board.OpenTile(new Position(4, 5));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 2));
        game.AddEnemyPirate(new TilePosition(3, 2));
        game.AddEnemyPirate(new TilePosition(4, 3));
        game.AddEnemyPirate(new TilePosition(4, 5));

        // Act - пират открывает коня
        game.SetMoveAndTurn(new TilePosition(2, 3), new TilePosition(2, 4));
        var moves = game.GetAvailableMoves().Where(m => m.From == pirate.Position).ToList();

        // Assert - вместе с нырком в воду доступен прыжок на чужой корабль
        Assert.Equivalent(new[]
            {
                new TilePosition(0, 3), new TilePosition(0, 5), new TilePosition(1, 6), new TilePosition(3, 6)
            },
            moves.Select(m => m.To));

        // Act - прыгаем на чужой корабль
        game.SetMoveAndTurn(3, 6);

        // Assert - пират погиб на чужом корабле
        Assert.Equal([pirate], game.Board.DeadPirates);
    }

    [Fact]
    public void PreOpenedHorse_GetAvailableMoves_ReturnOwnShipOnlyAmongWater()
    {
        // Arrange - заранее открытый конь, из воды с него достижимы свой корабль,
        // две клетки воды и чужой корабль
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 2), TileParams.Horse());
        var game = new TestGame(map);
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        game.Board.OpenTile(new Position(3, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        var from = new TilePosition(2, 2);

        // Act
        var moves = game.GetAvailableMoves().Where(m => m.From == from).ToList();

        // Assert - с заранее открытого коня в воду можно попасть только на свой корабль
        Assert.Equivalent(new[]
            {
                new TilePosition(1, 2), new TilePosition(2, 1), new TilePosition(2, 3), new TilePosition(2, 0)
            },
            moves.Select(m => m.To));
    }

    [Fact]
    public void OpenedArrowToPreOpenedHorseWithWaterOnly_Turn_PirateDies()
    {
        // Arrange - стрелка на клетке высадки ведёт на заранее открытого коня,
        // все восемь прыжков с которого ведут в воду
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.OneArrowUp());
        map.SetTile(new Position(2, 2), TileParams.Horse());
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(2, 2));
        var pirate = game.Board.Teams[OwnTeamId].Pirates.Single();

        // Act - высадка с корабля открывает стрелку, она уносит пирата на коня
        game.Turn();

        // Assert - заранее открытый конь в воду не прыгает, продолжения нет - пират погиб
        Assert.Equal([pirate], game.Board.DeadPirates);
    }

    [Fact]
    public void OpenedArrowOpensHorseWithWaterOnly_GetAvailableMoves_ReturnWaterDivesOnly()
    {
        // Arrange - стрелка на клетке высадки ведёт на закрытого коня,
        // все восемь прыжков с которого ведут в воду
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.OneArrowUp());
        map.SetTile(new Position(2, 2), TileParams.Horse());
        var game = new TestGame(map);

        // Act - высадка с корабля открывает стрелку, её продолжение открывает коня
        game.Turn();
        game.Turn();
        var moves = game.GetAvailableMoves();

        // Assert - доступны только нырки в воду
        Assert.Equal(8, moves.Count);
        Assert.All(moves, m => Assert.Equal(new TilePosition(2, 2), m.From));
        Assert.All(moves, m => Assert.Equal(TileType.Water, game.Board.Map[m.To.Position].Type));

        // Act - ныряем
        game.SetMoveAndTurn(0, 1);

        // Assert - пират плывёт
        var pirate = game.Board.Teams[OwnTeamId].Pirates.Single();
        Assert.Equal(new TilePosition(0, 1), pirate.Position);
        Assert.Null(game.Board.DeadPirates);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MissionerOpensHorseWithRumOnly_Turn_MissionerFallsInsteadOfDying(bool rumIsBarrel)
    {
        // Arrange - миссионер открывает коня: один прыжок ведёт на заранее открытую клетку с ромом,
        // остальные - в воду и на клетки, где стоят обычные пираты противника
        TileParams rumTile = rumIsBarrel ? TileParams.RumBarrel() : TileParams.RumBottle();
        var game = CreateGameWithMissionerNearHorse(rumTile, out var missioner);

        // Act - миссионер открывает коня
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 2), missioner);

        // Assert - миссионер жив, ром - его единственный ход
        Assert.Contains(missioner, game.Board.Teams[OwnTeamId].Pirates);
        var missionerMoves = game.GetAvailableMoves().Where(m => m.From == missioner.Position).ToList();
        var forcedMove = Assert.Single(missionerMoves);
        Assert.Equal(new TilePosition(1, 3), forcedMove.To);

        // Act - единственный вынужденный ход: на клетку с ромом
        game.SetMoveAndTurn(missioner.Position, new TilePosition(1, 3), missioner);

        // Assert - миссионер спился, а не погиб
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(1, 3), missioner.Position);
        Assert.True(missioner.IsFallen);
        Assert.Equal(rumIsBarrel, missioner.IsDrunk);
    }

    [Fact]
    public void MissionerOpensHorseWithWaterAndRum_GetAvailableMoves_ReturnDiveOnly()
    {
        // Arrange - то же, но одна клетка воды свободна
        var game = CreateGameWithMissionerNearHorse(TileParams.RumBarrel(), out var missioner, waterIsFree: true);

        // Act - миссионер открывает коня
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 2), missioner);

        // Assert - нырок в воду доступен, ром не предлагается
        var missionerMoves = game.GetAvailableMoves().Where(m => m.From == missioner.Position).ToList();
        var diveMove = Assert.Single(missionerMoves);
        Assert.Equal(new TilePosition(1, 1), diveMove.To);

        // Act - ныряем
        game.SetMoveAndTurn(1, 1);

        // Assert - миссионер плывёт и остаётся в обычном состоянии
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(1, 1), missioner.Position);
        Assert.False(missioner.IsFallen);
    }

    [Theory]
    [InlineData(PirateType.Usual)]
    [InlineData(PirateType.Friday)]
    [InlineData(PirateType.Missioner)]
    public void HeroLandsOnHorseWithEnemiesInWaterOnly_Turn_HeroDies(PirateType heroType)
    {
        // Arrange - в четырёх клетках воды вокруг коня плывут пираты противника,
        // с которыми герой не умеет драться
        PirateType enemiesType = EnemiesHeroCannotBeatInWater(heroType);
        var game = CreateGameWithHorseOnLandingAndEnemiesInWater(enemiesType, enemiesType);
        var hero = AddHeroOnShip(game, heroType);

        // Act - герой высаживается с корабля и открывает коня
        game.Turn(0, hero.Id);

        // Assert - других ходов нет - герой погиб
        Assert.Equal([hero], game.Board.DeadPirates);
    }

    [Theory]
    [InlineData(PirateType.Usual, PirateType.Usual)]
    [InlineData(PirateType.Friday, PirateType.Missioner)]
    [InlineData(PirateType.Missioner, PirateType.Friday)]
    public void HeroLandsOnHorseWithEnemyInWater_Dive_Turn_EnemyBeaten(PirateType heroType, PirateType enemyType)
    {
        // Arrange - в клетке воды (0, 2) плывёт пират противника, с которым герой может драться,
        // в остальных клетках воды - те, с кем он драться не умеет
        var game = CreateGameWithHorseOnLandingAndEnemiesInWater(enemyType, EnemiesHeroCannotBeatInWater(heroType));
        var hero = AddHeroOnShip(game, heroType);
        var enemy = game.Board.Teams[EnemyTeamId].Pirates.Single(p => p.Position == WaterAroundLandingHorse[0]);

        // Act - герой высаживается с корабля и открывает коня
        game.Turn(0, hero.Id);
        var diveMove = Assert.Single(game.GetAvailableMoves());

        // Assert - нырок к противнику - единственный ход;
        // для Пятницы и миссионера он гибельный, как говорит подсказка
        Assert.Equal(WaterAroundLandingHorse[0], diveMove.To);
        Assert.Equal(heroType != PirateType.Usual,
            game.Board.IsDeathMove(game.Board.Teams[OwnTeamId], hero, diveMove.To));

        // Act - ныряем к противнику
        game.Turn();

        // Assert - побеждённый в воде гибнет;
        // обычный пират побеждает, а Пятница и миссионер в обычном состоянии гибнут вместе с противником
        Assert.Contains(enemy, game.Board.DeadPirates!);
        Assert.Equal(heroType != PirateType.Usual, game.Board.DeadPirates!.Contains(hero));
    }
}

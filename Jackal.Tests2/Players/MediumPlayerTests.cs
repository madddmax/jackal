using System;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2.Players;

/// <summary>
/// Тесты бота средней силы: бот играет за одну команду,
/// команда противника добавляется отдельными пиратами и не ходит
/// </summary>
public class MediumPlayerTests
{
    [Fact]
    public void TwoBotTurns_CoinOnLanding_BotCarriesCoinToShip()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Coin());
        var game = new TestGame(map, players: [new MediumPlayer()]);

        // Act - высадка с корабля на сундук, затем ход бота
        game.Turn();
        game.Turn();

        // Assert - монета на корабле
        Assert.Equal(1, game.Board.Teams[0].Coins);
        Assert.All(game.Board.Teams[0].Pirates, pirate => Assert.Equal(new TilePosition(2, 0), pirate.Position));
    }

    [Fact]
    public void TwoBotTurns_BigCoinOnLanding_BotCarriesBigCoinWorthThree()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.BigCoin());
        var game = new TestGame(map, players: [new MediumPlayer()]);

        // Act
        game.Turn();
        game.Turn();

        // Assert - большая монета принесена и стоит три
        Assert.Equal(Constants.BigCoinValue, game.Board.Teams[0].Coins);
    }

    [Fact]
    public void BigAndSmallCoinsNearBot_BotTurn_BotGoesForBigCoinFirst()
    {
        // Arrange - в месте высадки пусто, рядом открыты сундук с монетой и сундук с большой монетой
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(1, 2), TileParams.Coin());
        map.SetTile(new Position(3, 2), TileParams.BigCoin());
        var game = new TestGame(map, players: [new MediumPlayer()]);
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(3, 2));

        // Act
        game.Turn();

        // Assert - пират пошёл к большой монете
        var pirate = Assert.Single(game.Board.Teams[0].Pirates);
        Assert.Equal(new TilePosition(3, 2), pirate.Position);
    }

    [Fact]
    public void OpenCannibalNearBot_ThreeBotTurns_BotStaysAlive()
    {
        // Arrange - в месте высадки пусто, рядом открытый людоед, остальные клетки закрыты
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(1, 2), TileParams.Cannibal());
        var game = new TestGame(map, players: [new MediumPlayer()]);
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));

        // Act
        game.Turn();
        game.Turn();
        game.Turn();

        // Assert - на людоеда бот не наступил
        Assert.Null(game.Board.DeadPirates);
        Assert.Single(game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void SingleOpenHoleNearBot_ThreeBotTurns_BotDoesNotGetStuck()
    {
        // Arrange - в месте высадки пусто, рядом единственная открытая пещера
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(1, 2), TileParams.Hole());
        var game = new TestGame(map, players: [new MediumPlayer()]);
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));

        // Act
        game.Turn();
        game.Turn();
        game.Turn();

        // Assert - в пещеру, из которой выхода нет, бот не полез
        var pirate = Assert.Single(game.Board.Teams[0].Pirates);
        Assert.False(pirate.IsInHole);
    }

    [Fact]
    public void CannonOnLandingShootsBackToShip_TwoBotTurns_BotMovesShip()
    {
        // Arrange - пушка в месте высадки стреляет пирата обратно на корабль, высадка ничего не даёт
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Cannon(DirectionType.Down));
        var game = new TestGame(map, mapSize: 7, players: [new MediumPlayer()]);

        // Act - высадка через пушку, затем ход бота
        game.Turn();
        game.Turn();

        // Assert - бот не повторяет бесполезную высадку, а сдвигает корабль; пираты едут на нём
        Assert.NotEqual(new Position(3, 0), game.Board.Teams[0].ShipPosition);
        Assert.All(game.Board.Teams[0].Pirates,
            pirate => Assert.Equal(new TilePosition(game.Board.Teams[0].ShipPosition), pirate.Position));
    }

    [Fact]
    public void PirateOnRespawnFortAndLostPirate_BotTurn_BotRespawnsPirate()
    {
        // Arrange - пират высадился на деревню, один пират команды погиб
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.RespawnFort());
        var game = new TestGame(map, piratesPerPlayer: 3, players: [new MediumPlayer()]);
        game.Turn();
        game.KillPirate(game.Board.Teams[0].Pirates.First(pirate => pirate.Position.Position == new Position(2, 0)));

        // Act
        game.Turn();

        // Assert - вместо ходьбы бот возродил пирата
        Assert.Equal(3, game.Board.Teams[0].Pirates.Length);
    }

    [Fact]
    public void PirateInTrapAndRumBottle_SecondPirateFar_BotTurn_BotFreesPirateWithRum()
    {
        // Arrange - в месте высадки закрытая ловушка: высадившийся пират попал в неё.
        // У команды бутылка рома, второй пират далеко, монеты можно донести до корабля
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Trap());
        map.SetTile(new Position(2, 3), TileParams.Coin());
        map.SetTile(new Position(4, 3), TileParams.Coin());
        var game = new TestGame(map, mapSize: 7, players: [new MediumPlayer()]);
        game.Board.Teams[0].RumBottles = 1;
        game.Turn();
        var trapped = Assert.Single(game.Board.Teams[0].Pirates);
        Assert.True(trapped.IsInTrap);

        game.Board.OpenTile(new Position(1, 3));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.Board.OpenTile(new Position(4, 1));
        game.Board.OpenTile(new Position(4, 2));
        game.Board.OpenTile(new Position(4, 3));
        game.AddOwnTeamPirate(new TilePosition(1, 3), PirateType.Usual);

        // Act
        game.Turn();

        // Assert - бот выручил пирата ромом, не дожидаясь, пока второй дойдёт пешком
        Assert.False(trapped.IsInTrap);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void MediumPlayer_EnemyFridayOnCannibal_BotTurns_BotDoesNotAttack()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Cannibal());

        // Act - высадка с корабля и ход рядом с Пятницей противника у людоеда
        var (game, friday) = PlayTwoBotTurns(map);

        // Assert - бот не пошёл на Пятницу у людоеда: пират жив, Пятница остался у противника
        Assert.Null(game.Board.DeadPirates);
        Assert.Single(game.Board.Teams[0].Pirates);
        Assert.Equal(1, friday.TeamId);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
    }

    [Fact]
    public void MediumPlayer_EnemyFridayOnEmptyTile_BotTurns_BotAttacksAndTakesFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход рядом с Пятницей противника на обычной клетке
        var (game, friday) = PlayTwoBotTurns(map);

        // Assert - на обычной клетке бот атакует Пятницу и переманивает его
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void MediumPlayer_OwnFridayNearBot_HasBottle_BotTurns_BotDoesNotUseRumOnFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход рядом со своим Пятницей, у команды бутылка
        var (game, friday) = PlayBotTurnWithOwnFriday(map);

        // Assert - бот не потратил бутылку на своего Пятницу: Пятница жив, бутылка на месте
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void MediumPlayer_EnemyFridayNearBot_HasBottle_BotTurns_BotDoesNotUseRumOnFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход рядом с Пятницей противника, у бота бутылка
        var (game, _) = PlayTwoBotTurns(map, rumBottles: 1);

        // Assert - бот не потратил бутылку на Пятницу противника: Пятница жив, бутылка на месте
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Theory]
    [InlineData(7, true)]
    [InlineData(7, false)]
    [InlineData(23, true)]
    [InlineData(23, false)]
    public void RandomMaps_MediumPlayerVersusEasyPlayer_BothSeats_GameFinishes(int mapId, bool mediumFirst)
    {
        // Arrange - расширенный набор, карта как в арене
        IPlayer[] players = mediumFirst
            ? [new MediumPlayer(), new EasyPlayer()]
            : [new EasyPlayer(), new MediumPlayer()];
        var game = new Game(new GameRequest(11, new RandomMapGenerator(mapId, 11, TilesPackFactory.Extended), players));

        // Act - движок проверяет номер хода и падает на неверном: тест проходит, только если все ходы легальны
        int turns = 0;
        while (game.IsGameOver == false && turns < 2000)
        {
            game.Turn();
            turns++;
        }

        // Assert
        Assert.True(game.IsGameOver);
    }

    [Fact]
    public void MediumPlayerVersusMediumPlayer_RandomMap_GameFinishes()
    {
        // Arrange - бот против самого себя: у обоих одинаковое имя, ход за соперника при траве не определить
        IPlayer[] players = [new MediumPlayer(), new MediumPlayer()];
        var game = new Game(new GameRequest(11, new RandomMapGenerator(9, 11, TilesPackFactory.Extended), players));

        // Act
        int turns = 0;
        while (game.IsGameOver == false && turns < 2000)
        {
            game.Turn();
            turns++;
        }

        // Assert
        Assert.True(game.IsGameOver);
    }

    /// <summary>
    /// Два хода бота: высадка с корабля на клетку (2,1),
    /// затем ход рядом с Пятницей противника на открытой клетке (2,2)
    /// </summary>
    private static (TestGame game, Pirate friday) PlayTwoBotTurns(IMapGenerator map, int rumBottles = 0)
    {
        var game = new TestGame(map, players: [new MediumPlayer()]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var friday = game.Board.Teams[1].Pirates.Single();
        game.Board.Teams[0].RumBottles = rumBottles;

        game.Turn();
        game.Turn();

        return (game, friday);
    }

    /// <summary>
    /// Два хода бота: высадка с корабля на клетку (2,1),
    /// затем ход рядом со своим Пятницей на открытой клетке (2,2), у команды бутылка рома
    /// </summary>
    private static (TestGame game, Pirate friday) PlayBotTurnWithOwnFriday(IMapGenerator map)
    {
        var game = new TestGame(map, players: [new MediumPlayer()]);
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        game.Turn();

        return (game, friday);
    }
}

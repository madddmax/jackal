using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2.Players;

/// <summary>
/// Тесты ботов: бот играет за одну команду,
/// команда противника добавляется отдельными пиратами и не ходит
/// </summary>
public class BotTests
{
    [Fact]
    public void VeryEasyPlayer_EnemyFridayOnCannibal_BotTurns_BotDoesNotAttack()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Cannibal());

        // Act - высадка с корабля и ход бота рядом с Пятницей у людоеда
        var (game, friday) = PlayTwoBotTurns(map, new VeryEasyPlayer());

        // Assert - бот не пошёл на Пятницу у людоеда: пират жив, Пятница остался у противника
        Assert.Null(game.Board.DeadPirates);
        Assert.Single(game.Board.Teams[0].Pirates);
        Assert.Equal(1, friday.TeamId);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
    }

    [Fact]
    public void EasyPlayer_EnemyFridayOnCannibal_BotTurns_BotDoesNotAttack()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Cannibal());

        // Act - высадка с корабля и ход бота рядом с Пятницей у людоеда
        var (game, friday) = PlayTwoBotTurns(map, new EasyPlayer());

        // Assert - бот не пошёл на Пятницу у людоеда: пират жив, Пятница остался у противника
        Assert.Null(game.Board.DeadPirates);
        Assert.Single(game.Board.Teams[0].Pirates);
        Assert.Equal(1, friday.TeamId);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
    }

    [Fact]
    public void VeryEasyPlayer_EnemyFridayOnEmptyTile_BotTurns_BotAttacksAndTakesFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход бота рядом с Пятницей на обычной клетке
        var (game, friday) = PlayTwoBotTurns(map, new VeryEasyPlayer());

        // Assert - на обычной клетке бот по-прежнему атакует Пятницу и переманивает его
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void EasyPlayer_EnemyFridayOnEmptyTile_BotTurns_BotAttacksAndTakesFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход бота рядом с Пятницей на обычной клетке
        var (game, friday) = PlayTwoBotTurns(map, new EasyPlayer());

        // Assert - на обычной клетке бот по-прежнему атакует Пятницу и переманивает его
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void VeryEasyPlayer_OwnFridayNearBot_HasBottle_BotTurns_BotDoesNotUseRumOnFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход бота рядом со своим Пятницей, у команды бутылка
        var (game, friday) = PlayBotTurnWithOwnFriday(map, new VeryEasyPlayer());

        // Assert - бот не потратил бутылку на свою Пятницу: Пятница жив, бутылка на месте
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void EasyPlayer_OwnFridayNearBot_HasBottle_BotTurns_BotDoesNotUseRumOnFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход бота рядом со своим Пятницей, у команды бутылка
        var (game, friday) = PlayBotTurnWithOwnFriday(map, new EasyPlayer());

        // Assert - бот не потратил бутылку на свою Пятницу: Пятница жив, бутылка на месте
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void VeryEasyPlayer_EnemyFridayNearBot_HasBottle_BotTurns_BotDoesNotUseRumOnFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход бота рядом с Пятницей противника, у бота бутылка
        var (game, _) = PlayTwoBotTurns(map, new VeryEasyPlayer(), rumBottles: 1);

        // Assert - бот не потратил бутылку на Пятницу противника: Пятница жив, бутылка на месте
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void EasyPlayer_EnemyFridayNearBot_HasBottle_BotTurns_BotDoesNotUseRumOnFriday()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);

        // Act - высадка с корабля и ход бота рядом с Пятницей противника, у бота бутылка
        var (game, _) = PlayTwoBotTurns(map, new EasyPlayer(), rumBottles: 1);

        // Assert - бот не потратил бутылку на Пятницу противника: Пятница жив, бутылка на месте
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void VeryEasyPlayer_CoinOnSpinnerUpperLevel_BotTurns_BotTakesCoin()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.SpinningForest());

        // Act - высадка с корабля, бот идёт за монетой на верхний уровень леса и уносит её вниз
        var game = PlayThreeBotTurnsToSpinnerCoin(map, new VeryEasyPlayer());

        // Assert - монета снята с верхнего уровня леса
        Assert.Equal(0, game.Board.Map[2, 2].Levels[1].Coins);
        Assert.Equal(1, game.Board.Map[2, 2].Levels[0].Coins);
    }

    [Fact]
    public void EasyPlayer_CoinOnSpinnerUpperLevel_BotTurns_BotTakesCoin()
    {
        // Arrange
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.SpinningForest());

        // Act - высадка с корабля, бот идёт за монетой на верхний уровень леса и уносит её вниз
        var game = PlayThreeBotTurnsToSpinnerCoin(map, new EasyPlayer());

        // Assert - монета снята с верхнего уровня леса
        Assert.Equal(0, game.Board.Map[2, 2].Levels[1].Coins);
        Assert.Equal(1, game.Board.Map[2, 2].Levels[0].Coins);
    }

    /// <summary>
    /// Три хода бота: высадка с корабля на клетку (2,1),
    /// затем бот идёт за монетой на открытый лес (2,2) и уносит её
    /// </summary>
    private static TestGame PlayThreeBotTurnsToSpinnerCoin(IMapGenerator map, IPlayer bot)
    {
        var game = new TestGame(map, players: [bot]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(new TilePosition(2, 2, 1));

        game.Turn();
        game.Turn();
        game.Turn();

        return game;
    }

    /// <summary>
    /// Два хода бота: высадка с корабля на клетку (2,1),
    /// затем ход рядом с Пятницей противника на открытой клетке (2,2)
    /// </summary>
    private static (TestGame game, Pirate friday) PlayTwoBotTurns(IMapGenerator map, IPlayer bot, int rumBottles = 0)
    {
        var game = new TestGame(map, players: [bot]);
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
    private static (TestGame game, Pirate friday) PlayBotTurnWithOwnFriday(IMapGenerator map, IPlayer bot)
    {
        var game = new TestGame(map, players: [bot]);
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // движок предлагает потратить бутылку на Пятницу
        Assert.Contains(game.GetAvailableMoves(), m => m.WithRumOnFriday);

        game.Turn();

        return (game, friday);
    }
}

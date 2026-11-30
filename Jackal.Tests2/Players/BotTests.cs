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

        // Assert - на обычной клетке бот по-прежнему атакует Пятницу и переманивает её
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

        // Assert - на обычной клетке бот по-прежнему атакует Пятницу и переманивает её
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, friday.TeamId);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
    }

    /// <summary>
    /// Два хода бота: высадка с корабля на клетку (2,1),
    /// затем ход рядом с Пятницей противника на открытой клетке (2,2)
    /// </summary>
    private static (TestGame game, Pirate friday) PlayTwoBotTurns(IMapGenerator map, IPlayer bot)
    {
        var game = new TestGame(map, players: [bot]);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var friday = game.Board.Teams[1].Pirates.Single();

        game.Turn();
        game.Turn();

        return (game, friday);
    }
}

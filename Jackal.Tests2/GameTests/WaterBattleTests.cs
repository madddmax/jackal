using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Xunit;

namespace Jackal.Tests2.GameTests;

/// <summary>
/// Бой в воде: побеждённый в воде пират гибнет
/// и не возвращается на свой корабль
/// </summary>
public class WaterBattleTests
{
    private const int OwnTeamId = 0;
    private const int EnemyTeamId = 1;

    private static Pirate PirateOf(TestGame game, int teamId, PirateType type) =>
        game.Board.Teams[teamId].Pirates.Single(p => p.Type == type);

    /// <summary>
    /// Погибший пират не числится ни в одном списке пиратов клеток карты
    /// </summary>
    private static void AssertDeadOffTheTiles(Board board, Pirate pirate) =>
        Assert.DoesNotContain(board.AllTiles(_ => true), tile => tile.Levels.Any(l => l.Pirates.Contains(pirate)));

    [Fact]
    public void PirateBeatsEnemyInWater_EnemyDiesAndStaysOffOwnShip()
    {
        // Arrange - наш пират и пират противника плывут в соседних клетках воды
        var game = new TestGame(new FixedMapGenerator([], []));
        game.Turn();
        game.AddEnemyTeamAndPirate(new TilePosition(1, 1));
        game.AddOwnTeamPirate(new TilePosition(1, 0), PirateType.Usual);
        var own = game.Board.Teams[OwnTeamId].Pirates.Single(p => p.Position == new TilePosition(1, 0));
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        // Act - наш пират заплывает к противнику
        game.SetMoveAndTurn(new TilePosition(1, 0), new TilePosition(1, 1));

        // Assert - противник погиб там, где его побили, и не вернулся на свой корабль,
        // наш пират жив
        Assert.Equal([enemy], game.Board.DeadPirates);
        Assert.Equal(new TilePosition(1, 1), enemy.Position);
        AssertDeadOffTheTiles(game.Board, enemy);
        Assert.Equal(new TilePosition(1, 1), own.Position);
        Assert.Contains(own, game.Board.Teams[OwnTeamId].Pirates);
    }

    [Fact]
    public void ShipCrushesEnemyFridayInWater_FridayDiesAndStaysOffOwnShip()
    {
        // Arrange - Пятница противника плывёт рядом с нашим кораблём
        var game = new TestGame(new FixedMapGenerator([], []), 7);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 0), type: PirateType.Friday);
        var friday = PirateOf(game, EnemyTeamId, PirateType.Friday);

        // Act - сдвигаем корабль на пловца
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(2, 0));

        // Assert - Пятница погиб там, где его побили, и не вернулся на свой корабль,
        // наш пират жив на сдвинутом корабле
        Assert.Equal([friday], game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 0), friday.Position);
        AssertDeadOffTheTiles(game.Board, friday);
        Assert.Equal(new TilePosition(2, 0), PirateOf(game, OwnTeamId, PirateType.Usual).Position);
        Assert.Equal(new Position(2, 0), game.Board.Teams[OwnTeamId].ShipPosition);
    }

    [Fact]
    public void EnemyDiesInWater_EmptyEnemyShipStaysOpenForFriday()
    {
        // Arrange - наш пират рядом с пушкой, она выстреливает в воду к пловцу противника;
        // наша Пятница стоит на стрелках рядом с кораблём противника
        var game = new TestGame(new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Cannon(DirectionType.Right),
            [new Position(2, 3)] = TileParams.FourArrowsPerpendicular(),
        }, []));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(4, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Friday);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);
        var friday = PirateOf(game, OwnTeamId, PirateType.Friday);

        // Act - наш пират заходит на пушку и прилетает к пловцу противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));

        // Assert - пловец погиб, его корабль опустел, и Пятница может шагнуть на него -
        // как на любой пустой чужой корабль
        Assert.Equal([enemy], game.Board.DeadPirates);
        var enemyShip = new TilePosition(game.Board.Teams[EnemyTeamId].ShipPosition);
        var fridayMoves = game.GetAvailableMoves().Where(m => m.From == friday.Position).ToList();
        Assert.Contains(fridayMoves, m => m.To == enemyShip);
        Assert.Empty(game.Board.Map[enemyShip].Pirates);
    }
}

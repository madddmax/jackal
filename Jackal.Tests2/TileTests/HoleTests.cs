using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class HoleTests
{
    [Fact]
    public void OneHole_GetAvailableMoves_ReturnNoAvailableMoves()
    {
        // Arrange
        var holeOnlyMap = new OneTileMapGenerator(
            TileParams.Hole()
        );
        var game = new TestGame(holeOnlyMap);
        
        // Act - высадка с корабля на дыру
        game.Turn();
        
        var moves = game.GetAvailableMoves();
        
        // Assert - не доступно ни одного хода, т.к. застряли в дыре
        Assert.Empty(moves);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void EmptyThenHoleThenNextPirateEmptyAndSameHole_GetAvailableMoves_ReturnNoAvailableMoves()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(emptyHoleLineMap, mapSize, piratesPerPlayer);
        
        // Act - высадка с корабля на пустое поле
        game.Turn();
        
        // выбираем ход - вперед на дыру
        game.SetMoveAndTurn(2, 2);
        
        // высадка с корабля вторым пиратом на пустое поле
        game.Turn();
        
        // выбираем ход - вперед на дыру
        game.SetMoveAndTurn(2, 2);
        
        var moves = game.GetAvailableMoves();
        
        // Assert - не доступно ни одного хода, т.к. оба пирата застряли в дыре
        Assert.Empty(moves);
        Assert.Equal(4, game.TurnNumber);
    }
    
    [Fact]
    public void EmptyThenHoleThenNextPirateEmptyAndOtherHole_GetAvailableMoves_ReturnAvailableMoves()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(emptyHoleLineMap, mapSize, piratesPerPlayer);
        
        // Act - высадка с корабля на пустое поле
        game.Turn();
        
        // выбираем ход - вперед на дыру
        game.SetMoveAndTurn(2, 2);
        
        // высадка с корабля вторым пиратом на пустое поле
        game.Turn();
        
        // выбираем ход - вперед и вправо на другую дыру
        game.SetMoveAndTurn(3, 2);
        
        var moves = game.GetAvailableMoves();
        
        // Assert - доступны новые ходы
        Assert.True(moves.Count > 0);
        Assert.Equal(4, game.TurnNumber);
    }
    
    [Fact]
    public void MoveOnHoleWhenEnemyPirateInOtherHole_GetAvailableMoves_ReturnNearestMoves()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(emptyHoleLineMap, mapSize, piratesPerPlayer);
        
        // Act - высадка с корабля на пустое поле
        game.Turn();
        
        // выбираем ход - вперед на дыру
        game.SetMoveAndTurn(2, 2);
        
        // высадка с корабля вторым пиратом на пустое поле
        game.Turn();
        
        // выбираем ход - вперед и вправо на другую дыру
        game.SetMoveAndTurn(3, 2);
        
        // убираем одного своего пирата
        var ownPirate = game.Board.Teams[0].Pirates[0];
        game.KillPirate(ownPirate);
        
        // выбираем ход - назад на пустое поле
        game.SetMoveAndTurn(2, 1);
        
        // добавляем пирата противника вперед и вправо на дыру
        game.AddEnemyTeamAndPirate(new TilePosition(3, 2));
        
        // выбираем ход - вперед на дыру
        game.SetMoveAndTurn(2, 2);
        
        var moves = game.GetAvailableMoves();
        
        // Assert - в дыру не провалились, доступны ходы на ближайшие клетки
        Assert.Equal(4, moves.Count);
        Assert.Equal(new TilePosition(2, 2), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2), // влево
                new(2, 1), // назад - пустая клетка
                new(2, 3), // вперед
                new(3, 2) // вправо
            },
            moves.Select(m => m.To)
        );
        Assert.Equal(6, game.TurnNumber);
    }
    
    [Fact]
    public void WaitMoveOnHole_Turn_ReturnAvailableMovesFromOtherHole()
    {
        // Arrange
        var arrowHoleLineMap = new TwoTileMapGenerator(
            TileParams.FourArrowsDiagonal(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(arrowHoleLineMap, mapSize, piratesPerPlayer);
        
        // Act - высадка с корабля на пустое стрелку
        game.Turn();
        
        // выбираем ход - вперед и влево на дыру
        game.SetMoveAndTurn(1, 2);
        
        // выбираем ход - вперед и вправо на другую дыру
        game.SetMoveAndTurn(3, 2);
        
        // убираем одного своего пирата
        var ownPirate = game.Board.Teams[0].Pirates[0];
        game.KillPirate(ownPirate);
        
        // ходим на ту же дыру где стоим
        var moves = game.GetAvailableMoves();
        var waitMove = moves.Single(x => x.From == x.To);
        game.SetMoveAndTurn(waitMove.From, waitMove.To);
        
        // выбираем единственный выход на другой дыре
        game.Turn();
        
        moves = game.GetAvailableMoves();
        
        // Assert - оказываемся на другой дыре
        Assert.NotEqual(waitMove.From, moves.First().From);
        Assert.Equal(3, game.TurnNumber);
    }

    [Fact]
    public void OneHoleWithEnemyPirate_MoveOnHole_Turn_BothPiratesStayInHole()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // открываем дыру и добавляем туда пирата противника
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));

        // заходим на дыру с пиратом противника
        game.SetMoveAndTurn(2, 2);

        var moves = game.GetAvailableMoves();

        // Assert - оба пирата остались в дыре, никто не атакован
        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), ownPirate.Position);
        Assert.True(ownPirate.IsInHole);

        var enemyPirate = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), enemyPirate.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.Empty(moves);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OneHoleWithEnemyMissioner_MoveOnHole_Turn_BothPiratesStayInHole()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // открываем дыру и добавляем туда миссионера противника
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);

        // заходим на дыру с миссионером противника
        game.SetMoveAndTurn(2, 2);

        // Assert - оба пирата остались в дыре, никто не погиб
        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), ownPirate.Position);
        Assert.True(ownPirate.IsInHole);

        var enemyMissioner = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), enemyMissioner.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OneHoleWithEnemyFriday_MoveOnHole_Turn_FridayStaysWithEnemyTeam()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // открываем дыру и добавляем туда Пятницу противника
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);

        // заходим на дыру с Пятницей противника
        game.SetMoveAndTurn(2, 2);

        // Assert - Пятница не захвачен, оба пирата остались в дыре
        var enemyFriday = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(1, enemyFriday.TeamId);
        Assert.Equal(new TilePosition(2, 2), enemyFriday.Position);

        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), ownPirate.Position);
        Assert.True(ownPirate.IsInHole);

        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OwnFridayComesInOneHoleWithEnemy_Turn_FridayStaysAlive()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // открываем дыру, добавляем туда пирата противника,
        // свой Пятница ставим рядом с дырой
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Пятница заходит на дыру с пиратом противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница жив и остался в дыре вместе с противником
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.True(friday.IsInHole);

        var enemyPirate = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), enemyPirate.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OwnFridayComesInOneHoleWithEnemyMissioner_Turn_BothAlive()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // открываем дыру, добавляем туда миссионера противника,
        // свой Пятница ставим рядом с дырой
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Пятница заходит на дыру с миссионером противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - в единственной дыре взаимоуничтожения нет, оба живы
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.True(friday.IsInHole);

        var enemyMissioner = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), enemyMissioner.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OwnMissionerComesInOneHoleWithEnemyFriday_Turn_BothAlive()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // открываем дыру, добавляем туда Пятницу противника,
        // своего миссионера ставим рядом с дырой
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // миссионер заходит на дыру с Пятницей противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - в единственной дыре взаимоуничтожения нет, оба живы
        Assert.Equal(new TilePosition(2, 2), missioner.Position);
        Assert.True(missioner.IsInHole);

        var enemyFriday = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), enemyFriday.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OwnAndEnemyPiratesInOneHoleThenSecondHole_Turn_AllStayingPiratesOnSecondHole()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(emptyHoleLineMap, mapSize, piratesPerPlayer);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // первый пират заходит на дыру и застревает в ней
        game.SetMoveAndTurn(2, 2);

        // добавляем пирата противника в ту же дыру
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));

        // высадка с корабля вторым пиратом на пустое поле
        game.Turn();

        // второй пират открывает вторую дыру
        game.SetMoveAndTurn(3, 2);

        // Assert - застрявшие пираты перенесены на вторую дыру и не атакованы,
        // открывший оказался на первой дыре
        var firstPirate = game.Board.Teams[0].Pirates[0];
        Assert.Equal(new TilePosition(3, 2), firstPirate.Position);
        Assert.False(firstPirate.IsInHole);

        var secondPirate = game.Board.Teams[0].Pirates[1];
        Assert.Equal(new TilePosition(2, 2), secondPirate.Position);

        var enemyPirate = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(3, 2), enemyPirate.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.True(game.GetAvailableMoves().Count > 0);
        Assert.Equal(4, game.TurnNumber);
    }

    [Fact]
    public void FridayAndMissionerInOneHoleThenSecondHole_Turn_BothDie()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(emptyHoleLineMap, mapSize, piratesPerPlayer);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // первый пират заходит на дыру и застревает в ней,
        // вместе с ним в дыре оказываются свой миссионер и Пятница противника
        game.SetMoveAndTurn(2, 2);
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Missioner);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);

        // высадка с корабля вторым пиратом на пустое поле
        game.Turn();

        // второй пират открывает вторую дыру, все переносится на неё
        game.SetMoveAndTurn(3, 2);

        // Assert - после переноса на второй дыре Пятница и миссионер
        // в обычном состоянии погибли оба, Пятница не захвачен
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.Equal(1, game.Board.DeadPirates.Single(p => p.Type == PirateType.Friday).TeamId);
        Assert.Contains(game.Board.DeadPirates, p => p.Type == PirateType.Missioner);

        var firstPirate = game.Board.Teams[0].Pirates[0];
        Assert.Equal(new TilePosition(3, 2), firstPirate.Position);

        var secondPirate = game.Board.Teams[0].Pirates[1];
        Assert.Equal(new TilePosition(2, 2), secondPirate.Position);

        Assert.Empty(game.Board.Teams[1].Pirates);
        Assert.Equal(4, game.TurnNumber);
    }

    [Theory]
    [InlineData(PirateType.Missioner)]
    [InlineData(PirateType.Friday)]
    public void HeroInHoleWithEnemyAfterSecondHole_OpenCrocodile_GetAvailableMoves_ReturnNoMoveViaCrocodile(
        PirateType heroType)
    {
        // Arrange - после открытия второй пещеры герой стоит в ней вместе с пиратом противника,
        // рядом с пещерой открытый крокодил
        var game = CreateGameWithHeroInHoleWithEnemy(heroType, out var hero, out _);
        game.Board.OpenTile(new Position(2, 3));

        // Act
        var heroMoves = game.GetAvailableMoves()
            .Where(m => m.From == hero.Position)
            .ToList();

        // Assert - крокодил вернул бы героя в пещеру к врагу, а герой не атакует:
        // такого хода нет в списке, остальные ходы доступны
        Assert.DoesNotContain(heroMoves, m => m.To.Position == new Position(2, 3));
        Assert.DoesNotContain(heroMoves, m => m.To == hero.Position);
        Assert.Contains(heroMoves, m => m.To == new TilePosition(2, 1));
    }

    [Theory]
    [InlineData(PirateType.Missioner)]
    [InlineData(PirateType.Friday)]
    public void HeroInHoleWithEnemyAfterSecondHole_StepsOnClosedCrocodile_Turn_HeroDies(PirateType heroType)
    {
        // Arrange - после открытия второй пещеры герой стоит в ней вместе с пиратом противника,
        // рядом с пещерой закрытый крокодил
        var game = CreateGameWithHeroInHoleWithEnemy(heroType, out var hero, out var enemy);

        // Act - герой наступает на крокодила
        game.SetMoveAndTurn(hero.Position, new TilePosition(2, 3), hero);

        // Assert - крокодил вернул бы героя в пещеру к врагу, а герой не атакует:
        // допустимых ходов нет - герой погиб, враг остался в пещере
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Contains(hero, game.Board.DeadPirates);
        Assert.DoesNotContain(hero, game.Board.Teams[0].Pirates);
        Assert.Equal(new TilePosition(1, 2), enemy.Position);
    }

    [Fact]
    public void OneHoleThenCaramba_Turn_StayingPiratesReturnToShips()
    {
        // Arrange - дыра впереди, карамба за ней
        var holeCarambaMap = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Hole(),
            [new Position(2, 3)] = TileParams.Caramba(),
        }, []);
        const int piratesPerPlayer = 2;
        var game = new TestGame(holeCarambaMap, piratesPerPlayer: piratesPerPlayer);

        // Act - высадка с корабля на пустое поле
        game.Turn();

        // первый пират заходит на дыру и застревает в ней,
        // вместе с ним в дыре оказывается пират противника
        game.SetMoveAndTurn(2, 2);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));

        // высадка с корабля вторым пиратом на пустое поле
        game.Turn();

        // второй пират обходит дыру и открывает карамбу
        game.SetMoveAndTurn(1, 2);
        game.SetMoveAndTurn(2, 3);

        // Assert - карамба вернула всех с дыры на корабли
        var firstPirate = game.Board.Teams[0].Pirates[0];
        Assert.Equal(new TilePosition(2, 0), firstPirate.Position);
        Assert.False(firstPirate.IsInHole);

        var secondPirate = game.Board.Teams[0].Pirates[1];
        Assert.Equal(new TilePosition(2, 0), secondPirate.Position);

        var enemyPirate = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 4), enemyPirate.Position);

        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(5, game.TurnNumber);
    }

    [Fact]
    public void MissionerInOneHole_GetAvailableMoves_ReturnNoRumOnMissionerMoves()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле,
        // добавляем миссионера рядом с пиратом и бутылку с ромом
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.Board.Teams[0].RumBottles = 1;

        // Assert - пока миссионер не в пещере, ром на миссионера доступен
        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnMissioner);

        // Act - миссионер заходит в единственную пещеру и застревает
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - застрявший миссионер не может быть целью использования рома
        Assert.True(missioner.IsInHole);
        moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void UsualPirateInOneHoleNearMissioner_GetAvailableMoves_ReturnNoRumOnMissionerMoves()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле,
        // пират заходит в единственную пещеру и застревает,
        // рядом с пещерой ставим миссионера в обычном состоянии и бутылку с ромом
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.Board.Teams[0].RumBottles = 1;

        // Assert - застрявший пират не может использовать ром на миссионере
        var stuckPirate = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        Assert.True(stuckPirate.IsInHole);

        var moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void OneHoleWithCoin_GetAvailableMoves_ReturnMovesWithAndWithoutCoin()
    {
        // Arrange - пустые клетки в месте высадки, впереди единственная открытая пещера,
        // монета лежит под пиратом
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(new TilePosition(2, 1));

        var moves = game.GetAvailableMoves()
            .Where(m => m.To == new TilePosition(2, 2))
            .ToList();

        // Assert - в единственную пещеру можно зайти с монетой и без монеты
        Assert.Equal(2, moves.Count);
        Assert.Single(moves, m => m.WithCoin);
        Assert.Single(moves, m => !m.WithCoin && !m.WithBigCoin);
    }

    [Fact]
    public void OneHoleWithEnemy_BringCoin_Turn_PirateStuckAndCoinInHole()
    {
        // Arrange - в единственной открытой пещере пират противника, под нашим пиратом монета
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        game.AddCoin(new TilePosition(2, 1));

        // заходим в пещеру с монетой
        game.SetMoveAndTurn(2, 2, withCoin: true);

        // Assert - пират застрял в пещере вместе с соперником, монета занесена на клетку пещеры
        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), ownPirate.Position);
        Assert.True(ownPirate.IsInHole);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 1)].Coins);
        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].Coins);

        var enemyPirate = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), enemyPirate.Position);
        Assert.Null(game.Board.DeadPirates);
    }

    [Fact]
    public void OneHoleWithEnemy_BringBigCoin_Turn_PirateStuckAndBigCoinInHole()
    {
        // Arrange - в единственной открытой пещере пират противника, под нашим пиратом большая монета
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        game.Board.Map[new TilePosition(2, 1)].BigCoins++;

        // Assert - большая монета тоже заносится в пещеру
        var moves = game.GetAvailableMoves();
        Assert.Single(moves, m => m.To == new TilePosition(2, 2) && m.WithBigCoin);

        // Act - заходим в пещеру с большой монетой
        game.SetMoveAndTurn(2, 2, withBigCoin: true);

        // Assert - пират застрял в пещере, большая монета на клетке пещеры
        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.True(ownPirate.IsInHole);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 1)].BigCoins);
        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].BigCoins);
    }

    [Fact]
    public void OneHoleWithCoinThenSecondHole_Turn_CoinStaysOnFirstHole()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        const int mapSize = 5;
        const int piratesPerPlayer = 2;
        var game = new TestGame(emptyHoleLineMap, mapSize, piratesPerPlayer);

        // Act - высадка с корабля первым пиратом
        game.Turn();

        // первый пират заносит монету в единственную открытую пещеру и застревает в ней
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(new TilePosition(2, 1));
        game.SetMoveAndTurn(2, 2, withCoin: true);

        // высадка с корабля вторым пиратом
        game.Turn();

        // второй пират открывает вторую пещеру
        game.SetMoveAndTurn(3, 2);

        // Assert - застрявший пират перенесён на вторую пещеру, монета осталась на первой
        var firstPirate = game.Board.Teams[0].Pirates[0];
        Assert.Equal(new TilePosition(3, 2), firstPirate.Position);
        Assert.False(firstPirate.IsInHole);

        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].Coins);
        Assert.Equal(0, game.Board.Map[new TilePosition(3, 2)].Coins);
    }

    [Fact]
    public void OwnFridayBringsCoinInOneHoleWithEnemy_Turn_FridayStuckAndCoinInHole()
    {
        // Arrange - в единственной открытой пещере пират противника,
        // свой Пятница стоит рядом с монетой
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.AddCoin(new TilePosition(2, 1));

        // Пятница заносит монету в пещеру к сопернику
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday, withCoin: true);

        // Assert - Пятница жив и застрял в пещере, монета на клетке пещеры
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.True(friday.IsInHole);
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 1)].Coins);
        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].Coins);
    }

    [Fact]
    public void RandomMap_HoleTile_Rotated()
    {
        // Arrange - направления клеток пещеры на случайных картах
        const int mapSize = 13;
        var directions = new List<DirectionType>();
        for (var mapId = 1; mapId <= 200; mapId++)
        {
            var randomMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Extended);
            directions.AddRange(GetAllLandPositions(mapSize)
                .Select(randomMap.GetNext)
                .Where(tile => tile.Type == TileType.Hole)
                .Select(tile => tile.Direction));
        }

        // Assert - направление задаёт генератор случайно: встречаются все четыре поворота
        Assert.Equal(4, directions.Distinct().Count());
    }

    /// <summary>
    /// Игра, где после открытия второй пещеры свой герой и пират противника
    /// оказались вместе в пещере (1, 2), рядом с ней крокодил (2, 3)
    /// </summary>
    private static TestGame CreateGameWithHeroInHoleWithEnemy(PirateType heroType, out Pirate hero, out Pirate enemy)
    {
        var holeLineMap = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Hole(),
            [new Position(1, 2)] = TileParams.Hole(),
            [new Position(2, 3)] = TileParams.Crocodile(),
        }, []);
        var game = new TestGame(holeLineMap);

        // Act - высадка с корабля на пустое поле
        game.Turn();
        var usual = game.Board.Teams[0].Pirates.Single();

        // герой открывает первую пещеру и застревает в ней,
        // туда же встаёт пират противника
        game.AddOwnTeamPirate(new TilePosition(2, 1), heroType);
        hero = game.Board.Teams[0].Pirates.Single(p => p.Type == heroType);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), hero);
        Assert.True(hero.IsInHole);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        enemy = game.Board.Teams[1].Pirates.Single();

        // обычный пират открывает вторую пещеру - застрявшие переходят на неё
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(1, 2), usual);

        Assert.Equal(new TilePosition(1, 2), hero.Position);
        Assert.Equal(new TilePosition(1, 2), enemy.Position);
        return game;
    }

    /// <summary>
    /// Все клетки суши карты
    /// </summary>
    private static IEnumerable<Position> GetAllLandPositions(int mapSize)
    {
        for (var x = 1; x <= mapSize - 2; x++)
        {
            for (var y = 1; y <= mapSize - 2; y++)
            {
                var position = new Position(x, y);
                if (Utils.InCorners(position, 1, mapSize - 2) == false)
                    yield return position;
            }
        }
    }
}
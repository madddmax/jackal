using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Actions;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class MissionerTests
{
    [Fact]
    public void OneMissioner_Turn_ReturnNewPirate()
    {
        // Arrange - миссионер в месте высадки, остальные клетки пустые
        var missionerMap = new ThreeTileMapGenerator(TileParams.Missioner(), TileParams.Empty(), TileParams.Empty());
        var game = new TestGame(missionerMap);

        // Act - высадка с корабля на миссионера
        game.Turn();

        // Assert - пиратов стало больше: 1 обычный и 1 миссионер в месте высадки
        Assert.Equal(2, game.Board.AllPirates.Count);
        var missioner = game.Board.AllPirates.Single(p => p.Type == PirateType.Missioner);
        Assert.Equal(PirateType.Usual, game.Board.AllPirates.Single(p => p != missioner).Type);
        Assert.Equal(new TilePosition(2, 1), missioner.Position);
        Assert.Equal(0, missioner.TeamId);
        Assert.False(missioner.IsFallen);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void OneMissionerThenShipThenSameMissionerAgain_Turn_ReturnOneNewPirate()
    {
        // Arrange - миссионер в месте высадки, остальные клетки пустые
        var missionerMap = new ThreeTileMapGenerator(TileParams.Missioner(), TileParams.Empty(), TileParams.Empty());
        var game = new TestGame(missionerMap);

        // Act - высадка с корабля на миссионера
        game.Turn();

        // обратно на корабль
        game.SetMoveAndTurn(2, 0);

        // высадка с корабля на уже открытого миссионера
        game.Turn();

        // Assert - пиратов не прибавилось: 1 обычный и 1 миссионер
        Assert.Equal(2, game.Board.AllPirates.Count);
        Assert.Single(game.Board.AllPirates.Where(p => p.Type == PirateType.Usual));
        Assert.Single(game.Board.AllPirates.Where(p => p.Type == PirateType.Missioner));
        Assert.Equal(3, game.TurnNumber);
    }

    [Fact]
    public void LighthouseThenSearchMissioner_Turn_ReturnNoNewPirate()
    {
        // Arrange - маяк в месте высадки и единственный миссионер рядом
        var lighthouseMissionerMap = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 1)] = TileParams.Lighthouse(),
            [new Position(2, 2)] = TileParams.Missioner(),
        });
        var game = new TestGame(lighthouseMissionerMap);

        // Act - высадка с корабля на маяк
        game.Turn();

        // по очереди смотрим неизвестные клетки: все клетки с миссионером
        game.Turn();
        game.Turn();
        game.Turn();
        game.Turn();

        // Assert - пиратов не прибавилось: 1 обычный, миссионер остался на клетке
        Assert.Single(game.Board.AllPirates);
        Assert.Equal(TileType.Missioner, game.Board.Map[2, 2].Type);
        Assert.False(game.Board.Map[2, 2].Used);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void MissionerNearEnemy_GetAvailableMoves_ReturnNoMoveToEnemy()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.Empty(), out _);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - доступно 3 хода: на две закрытые клетки и на корабль, к врагу хода нет
        Assert.Equal(3, missionerMoves.Count);
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(2, 2));
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(2, 0));
    }

    [Fact]
    public void UsualOnMissionerCell_EnemyNearby_GetAvailableMoves_ReturnNoAttack()
    {
        // Arrange - обычный пират на одной клетке с миссионером
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        Assert.Equal(missioner.Position, usual.Position);

        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));

        // Act
        var moves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - с клетки миссионера нельзя атаковать сразу,
        // но шагнуть вбок и на корабль можно
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(2, 2));
        Assert.Contains(moves, m => m.To.Position == new Position(1, 2));
        Assert.Contains(moves, m => m.To.Position == new Position(2, 0));
    }

    [Fact]
    public void UsualOnMissionerCell_CompositeMoveThroughArrow_ReturnAttackMove()
    {
        // Arrange - миссионер и обычный пират на одной клетке,
        // рядом стрелка, в конце стрелки враг
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.OneArrowUp(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);

        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3));

        // Act
        var moves = game.GetAvailableMoves();
        var compositeAttack = moves.Single(m => m.From == new TilePosition(2, 1) &&
                                                m.To.Position == new Position(2, 3));

        // Assert - составной ход по стрелке с атакой доступен обычному пирату,
        // миссионер в обычном состоянии такой ход сделать не может
        Assert.True(game.Board.CanMakeMove(usual, compositeAttack));
        Assert.False(game.Board.CanMakeMove(missioner, compositeAttack));
    }

    [Fact]
    public void UsualOnMissionerCell_EnemyFridayNearby_GetAvailableMoves_ReturnNoAttackMoveForUsual()
    {
        // Arrange - обычный пират и миссионер на одной клетке, рядом Пятница противника
        var game = CreateGameWithUsualAndMissionerOnLanding(
            TileParams.Empty(), TileParams.Empty(), out var usual, out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);

        // Act
        var moveToFriday = Assert.Single(game.GetAvailableMoves(),
            m => m.From == usual.Position && m.To.Position == new Position(2, 2));

        // Assert - ход на Пятницу предложен только миссионеру:
        // обычный пират с клетки, где стоит миссионер, не атакует
        Assert.Equal([missioner], game.Board.GetMoveActors(0, moveToFriday));
        Assert.False(game.Board.CanMakeMove(usual, moveToFriday));
        Assert.True(game.Board.CanMakeMove(missioner, moveToFriday));

        // Act - ход сделан - его делает миссионер
        game.SetMoveAndTurn(usual.Position, new TilePosition(2, 2), usual);

        // Assert - погибли миссионер и Пятница, обычный пират остался на месте и не переманил Пятницу
        Assert.Equal(new TilePosition(2, 1), usual.Position);
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.DoesNotContain(missioner, game.Board.Teams[0].Pirates);
        Assert.Empty(game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void UsualOnMissionerCell_ArrowLeadsToEnemyFriday_GetAvailableMoves_ReturnAttackMoveForUsual()
    {
        // Arrange - обычный пират и миссионер в месте высадки, за стрелкой Пятница противника
        var game = CreateGameWithUsualAndMissionerOnLanding(
            TileParams.Empty(), TileParams.OneArrowUp(), out var usual, out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3), type: PirateType.Friday);

        // Act
        var compositeMove = Assert.Single(game.GetAvailableMoves(),
            m => m.From == usual.Position && m.To.Position == new Position(2, 3));

        // Assert - через стрелку атаковать можно: ход доступен обоим
        Assert.Contains(usual, game.Board.GetMoveActors(0, compositeMove));
        Assert.Contains(missioner, game.Board.GetMoveActors(0, compositeMove));
    }

    [Fact]
    public void UsualOnMissionerCell_ArrowLeadsToAdjacentEnemyFriday_GetAvailableMoves_ReturnOneAttackMoveForBoth()
    {
        // Arrange - карта 7x7: обычный пират и миссионер в месте высадки,
        // слева стрелка по диагонали вправо-вверх - она ведёт на клетку над пиратами,
        // где стоит Пятница противника: в эту клетку есть и прямой ход, и ход через стрелку
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 1)] = TileParams.OneArrowDiagonal(),
        });
        var game = new TestGame(map, 7);
        game.SetMoveAndTurn(3, 1);
        game.AddOwnTeamPirate(new TilePosition(3, 1), PirateType.Missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.Board.OpenTile(new Position(2, 1));
        game.Board.OpenTile(new Position(3, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(3, 2), type: PirateType.Friday);

        // Act
        var movesToFriday = game.GetAvailableMoves()
            .Where(m => m.From == usual.Position && m.To.Position == new Position(3, 2))
            .ToList();

        // Assert - прямой ход и ход через стрелку - это один ход, и он доступен обоим:
        // обычному пирату - через стрелку, миссионеру - напрямую
        var move = Assert.Single(movesToFriday);
        Assert.Contains(usual, game.Board.GetMoveActors(0, move));
        Assert.Contains(missioner, game.Board.GetMoveActors(0, move));
    }

    [Fact]
    public void UsualOnMissionerCell_HorseLeadsToAdjacentEnemyFriday_DirectMoveListedFirst_ReturnAttackMoveForUsual()
    {
        // Arrange - карта 7x7: обычный пират и миссионер в месте высадки, справа конь,
        // его прыжок ведёт на соседнюю по диагонали клетку с Пятницей противника:
        // в эту клетку есть и прямой ход, и ход через коня.
        // Миссионер в списке пиратов стоит раньше обычного (так бывает у возрождённого пирата),
        // поэтому прямой ход попадает в список ходов первым, а ход через коня - вторым
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(4, 1)] = TileParams.Horse(),
        });
        var game = new TestGame(map, 7);
        game.SetMoveAndTurn(3, 1);
        game.AddOwnTeamPirate(new TilePosition(3, 1), PirateType.Missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.Board.Teams[0].Pirates = [missioner, usual];
        game.Board.OpenTile(new Position(4, 1));
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);

        // Act
        var movesToFriday = game.GetAvailableMoves()
            .Where(m => m.From == usual.Position && m.To.Position == new Position(2, 2))
            .ToList();

        // Assert - ходы объединились в один, и он доступен обоим:
        // обычному пирату - через коня, миссионеру - напрямую
        var move = Assert.Single(movesToFriday);
        Assert.Contains(usual, game.Board.GetMoveActors(0, move));
        Assert.Contains(missioner, game.Board.GetMoveActors(0, move));
    }

    [Fact]
    public void UsualAndFridayOnCell_EnemyMissionerNearby_GetAvailableMoves_ReturnNoAttackMoveForUsual()
    {
        // Arrange - обычный пират и Пятница в месте высадки, рядом миссионер противника в обычном состоянии
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        var usual = game.Board.Teams[0].Pirates.Single();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        var enemyMissioner = game.Board.Teams[1].Pirates.Single();

        // Act
        var moveToMissioner = Assert.Single(game.GetAvailableMoves(),
            m => m.From == usual.Position && m.To.Position == new Position(2, 2));

        // Assert - ход на миссионер предложен только Пятнице:
        // обычный пират, напав на миссионера, погиб бы
        Assert.Equal([friday], game.Board.GetMoveActors(0, moveToMissioner));
        Assert.False(game.Board.CanMakeMove(usual, moveToMissioner));
        Assert.True(game.Board.CanMakeMove(friday, moveToMissioner));

        // Act - ход сделан - его делает Пятница
        game.SetMoveAndTurn(usual.Position, new TilePosition(2, 2), usual);

        // Assert - погибли Пятница и миссионер, обычный пират жив
        Assert.Equal(new TilePosition(2, 1), usual.Position);
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.DoesNotContain(enemyMissioner, game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void EnemyMissionerNearby_GetAvailableMoves_ReturnNoAttackMoveToHim()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);

        // Act
        var moves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - обычного миссионера нельзя атаковать,
        // на соседние закрытые клетки ходить можно
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(2, 2));
        Assert.Contains(moves, m => m.To.Position == new Position(1, 2));
    }

    [Fact]
    public void UsualOpensArrowToEnemyMissioner_Turn_UsualDies()
    {
        // Arrange
        var map = new ThreeTileMapGenerator(TileParams.Empty(), TileParams.OneArrowUp(), TileParams.Empty());
        var game = new TestGame(map);

        // высадка с корабля
        game.Turn();

        // миссионер противника в конце закрытой стрелки
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3), type: PirateType.Missioner);
        var enemyMissioner = game.Board.Teams[1].Pirates.Single();

        // Act - обычный пират открывает стрелку, которая ведёт к миссионеру
        game.SetMoveAndTurn(2, 2);

        // Assert - напасть на миссионера случайно нельзя - пират погиб,
        // миссионер остался жив на своей клетке
        Assert.Equal(PirateType.Usual, game.Board.DeadPirates.Single().Type);
        Assert.Equal(new TilePosition(2, 3), enemyMissioner.Position);
        Assert.Contains(enemyMissioner, game.Board.Teams[1].Pirates);
        Assert.False(enemyMissioner.IsFallen);
    }

    [Fact]
    public void MissionerAttacksEnemyFriday_Turn_BothDie()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var enemyFriday = game.Board.Teams[1].Pirates.Single();

        // Act - миссионер заходит на клетку с Пятницей
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - погибли оба героя
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.Equal(PirateType.Missioner, game.Board.DeadPirates.Single(p => p.Type == PirateType.Missioner).Type);
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single(p => p.Type == PirateType.Friday).Type);
        Assert.DoesNotContain(missioner, game.Board.Teams[0].Pirates);
        Assert.Empty(game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void FridayAttacksEnemyMissioner_Turn_BothDie()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        var enemyMissioner = game.Board.Teams[1].Pirates.Single();

        // Act - Пятница атакует миссионера противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - погибли оба героя
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.Contains(game.Board.DeadPirates, p => p == friday);
        Assert.Contains(game.Board.DeadPirates, p => p == enemyMissioner);
        Assert.Empty(game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday));
        Assert.Empty(game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void MissionerComesToOwnFridayCell_Turn_BothDie()
    {
        // Arrange - миссионер и Пятница одной команды
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Act - миссионер после своего хода оказался на одной клетке с Пятницей
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - погибают оба
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.Contains(game.Board.DeadPirates, p => p == missioner);
        Assert.Contains(game.Board.DeadPirates, p => p == friday);
        Assert.Single(game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Usual));
    }

    [Fact]
    public void CarambaMovesHeroesOnOneShip_Turn_BothDie()
    {
        // Arrange - свой Пятница и свой миссионер на разных клетках
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Caramba(),
        });
        var game = new TestGame(map);
        game.Turn();

        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(3, 2));
        game.AddOwnTeamPirate(new TilePosition(1, 2), PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(3, 2), PirateType.Missioner);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // Act - обычный пират заходит на Карамбу, все пираты возвращаются на корабль
        game.SetMoveAndTurn(2, 2);

        // Assert - Пятница и миссионер оказались на одном корабле - погибают оба
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.Contains(game.Board.DeadPirates, p => p == friday);
        Assert.Contains(game.Board.DeadPirates, p => p == missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        Assert.Equal(new TilePosition(2, 0), usual.Position);
    }

    [Fact]
    public void MissionerAndFridayOnSpinningDifferentLevels_StepDown_Turn_BothDie()
    {
        // Arrange - миссионер на верхнем уровне вертушки, своя Пятница на нижнем
        var game = CreateGameWithMissioner(TileParams.SpinningForest(), out var missioner);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);
        Assert.Equal(new TilePosition(2, 2, 1), missioner.Position);

        game.AddOwnTeamPirate(new TilePosition(2, 2, 0), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Act - обычный пират делает ход, герои на разных уровнях - живы
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        Assert.Null(game.Board.DeadPirates);

        // миссионер спускается на уровень Пятницы
        game.SetMoveAndTurn(new TilePosition(2, 2, 1), new TilePosition(2, 2, 0), missioner);

        // Assert - оказались на одной клетке на одном уровне - погибают оба
        Assert.Equal(2, game.Board.DeadPirates.Count);
        Assert.Contains(game.Board.DeadPirates, p => p == missioner);
        Assert.Contains(game.Board.DeadPirates, p => p == friday);
    }

    [Fact]
    public void MissionerComesToOwnFridaysCell_Turn_AllDie()
    {
        // Arrange - миссионер и две Пятницы одной команды
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var fridays = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday).ToList();

        // Act - миссионер после своего хода оказался на одной клетке с двумя Пятницами
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - на клетке погибают все Пятницы и все миссионеры в обычном состоянии - все трое
        List<Pirate> dead = game.Board.DeadPirates ?? [];
        Assert.Equal(3, dead.Count);
        Assert.Contains(dead, p => p == missioner);
        Assert.All(fridays, p => Assert.Contains(dead, d => d == p));
        Assert.Single(game.Board.Teams[0].Pirates, p => p.Type == PirateType.Usual);
    }

    [Fact]
    public void MissionerAttacksEnemyFridays_Turn_AllDie()
    {
        // Arrange - миссионер заходит на клетку с двумя Пятницами противника
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        game.AddEnemyPirate(new TilePosition(2, 2), PirateType.Friday);
        var enemyFridays = game.Board.Teams[1].Pirates.ToList();

        // Act - миссионер атакует Пятниц противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - на клетке погибают все трое
        List<Pirate> dead = game.Board.DeadPirates ?? [];
        Assert.Equal(3, dead.Count);
        Assert.Contains(dead, p => p == missioner);
        Assert.All(enemyFridays, p => Assert.Contains(dead, d => d == p));
        Assert.DoesNotContain(game.Board.Teams[1].Pirates, p => p.Type == PirateType.Friday);
    }

    [Fact]
    public void MissionerComesToOwnAndEnemyFridaysCell_Turn_AllDie()
    {
        // Arrange - на клетке свой и чужой Пятницы, туда заходит свой миссионер
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var ownFriday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        var enemyFriday = game.Board.Teams[1].Pirates.Single();

        // Act - миссионер атакует чужого Пятницу
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - погибают оба Пятницы и миссионер
        List<Pirate> dead = game.Board.DeadPirates ?? [];
        Assert.Equal(3, dead.Count);
        Assert.Contains(dead, p => p == missioner);
        Assert.Contains(dead, p => p == ownFriday);
        Assert.Contains(dead, p => p == enemyFriday);
    }

    [Fact]
    public void FridayAttacksEnemyMissioners_Turn_AllFridaysAndNormalMissionersDie()
    {
        // Arrange - Пятница заходит на клетку с двумя миссионерами противника в обычном состоянии и одним спившимся
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        game.AddEnemyPirate(new TilePosition(2, 2), PirateType.Missioner);
        game.AddEnemyPirate(new TilePosition(2, 2), PirateType.Missioner);
        var enemyMissioners = game.Board.Teams[1].Pirates.ToList();
        enemyMissioners[2].IsFallen = true;

        // Act - Пятница атакует миссионеров противника
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - погибли Пятница и оба миссионера в обычном состоянии, спившийся жив
        List<Pirate> dead = game.Board.DeadPirates ?? [];
        Assert.Equal(3, dead.Count);
        Assert.Contains(dead, p => p == friday);
        Assert.Contains(dead, p => p == enemyMissioners[0]);
        Assert.Contains(dead, p => p == enemyMissioners[1]);
        Assert.DoesNotContain(dead, p => p == enemyMissioners[2]);
        Assert.Equal([enemyMissioners[2]], game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void MissionerOnTileWithCoins_GetAvailableMoves_ReturnNoCoinMoves()
    {
        // Arrange - монета на клетке миссионера
        var game = CreateGameWithMissioner(TileParams.Empty(), out var missioner);
        game.AddCoin(new TilePosition(2, 1));

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - миссионер в обычном состоянии не переносит монеты,
        // но обычные ходы доступны
        Assert.DoesNotContain(missionerMoves, m => m.WithCoin);
        Assert.DoesNotContain(missionerMoves, m => m.WithBigCoin);
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(1, 2));
    }

    [Fact]
    public void MissionerReturnsToLandingWithCoins_GetAvailableMoves_ReturnNoCoinMoveForMissioner()
    {
        // Arrange - карта extended на одну команду: в месте высадки 2 монеты,
        // ближе к центру - миссионер
        const int mapSize = 13;
        var landing = new Position((mapSize - 1) / 2, 1);
        var map = new TestMapGenerator(1, mapSize, TilesPackFactory.Extended)
            .SetTile(landing, TileParams.Coin(2))
            .SetTile(new Position(landing.X, landing.Y + 1), TileParams.Missioner());
        var game = new TestGame(map, mapSize);
        var landingPosition = new TilePosition(landing);
        var missionerPosition = new TilePosition(landing.X, landing.Y + 1);

        // Act - высадка открывает 2 монеты
        game.SetMoveAndTurn(landing.X, landing.Y);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);

        // тем же пиратом без монеты ближе к центру - открываем миссионера
        game.SetMoveAndTurn(landingPosition, missionerPosition, usual);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // пират возвращается на клетку высадки
        game.SetMoveAndTurn(missionerPosition, landingPosition, usual);

        // миссионер возвращается на клетку высадки
        game.SetMoveAndTurn(missionerPosition, landingPosition, missioner);

        var moves = game.GetAvailableMoves();

        // Assert - оба героя на клетке высадки, монеты на месте, миссионер в обычном состоянии
        Assert.Equal(landingPosition, usual.Position);
        Assert.Equal(landingPosition, missioner.Position);
        Assert.False(missioner.IsFallen);
        Assert.Equal(2, game.Board.Map[landing].Coins);

        // обычному пирату перенос монеты на корабль предлагается
        var coinMoves = moves.Where(m => m.From == landingPosition && (m.WithCoin || m.WithBigCoin)).ToList();
        Assert.Contains(coinMoves, m => m.To.Position == game.Board.Teams[0].ShipPosition);
        Assert.All(coinMoves, m => Assert.Contains(usual, game.Board.GetMoveActors(0, m)));

        // миссионеру предлагаются только ходы без монеты
        var missionerMoves = moves.Where(m => game.Board.GetMoveActors(0, m).Contains(missioner)).ToList();
        Assert.Contains(missionerMoves, m => m.To.Position == game.Board.Teams[0].ShipPosition);
        Assert.DoesNotContain(missionerMoves, m => m.WithCoin);
        Assert.DoesNotContain(missionerMoves, m => m.WithBigCoin);
    }

    [Fact]
    public void UsualAndMissionerOnBigCoinTile_GetAvailableMoves_ReturnNoBigCoinMoveForMissioner()
    {
        // Arrange - обычный пират и миссионер на клетке высадки с большой монетой
        var game = CreateGameWithUsualAndMissionerOnLanding(
            TileParams.BigCoin(), TileParams.Empty(), out var usual, out var missioner);

        // Act + Assert - большая монета на корабль доступна только обычному пирату
        AssertCoinMovesNotForMissioner(game, usual, missioner, game.Board.Teams[0].ShipPosition);
    }

    [Fact]
    public void UsualAndMissionerWithCoinNearBalloon_GetAvailableMoves_ReturnNoCoinMoveForMissioner()
    {
        // Arrange - обычный пират с монетой и миссионер в месте высадки, рядом воздушный шар
        var game = CreateGameWithUsualAndMissionerOnLanding(
            TileParams.Empty(), TileParams.Balloon(), out var usual, out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(usual.Position);

        // Act + Assert - ход с монетой на шар доступен только обычному пирату
        AssertCoinMovesNotForMissioner(game, usual, missioner, new Position(2, 2));
    }

    [Fact]
    public void UsualAndMissionerWithCoinNearCannon_GetAvailableMoves_ReturnNoCoinMoveForMissioner()
    {
        // Arrange - обычный пират с монетой и миссионер в месте высадки, рядом пушка
        var game = CreateGameWithUsualAndMissionerOnLanding(
            TileParams.Empty(), TileParams.Cannon(DirectionType.Up), out var usual, out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(usual.Position);

        // Act + Assert - ход с монетой на пушку доступен только обычному пирату
        AssertCoinMovesNotForMissioner(game, usual, missioner, new Position(2, 2));
    }

    [Fact]
    public void UsualAndMissionerWithCoinNearArrow_GetAvailableMoves_ReturnNoCoinMoveForMissioner()
    {
        // Arrange - обычный пират с монетой и миссионер в месте высадки,
        // рядом стрелка, за ней открытая клетка
        var game = CreateGameWithUsualAndMissionerOnLanding(
            TileParams.Empty(), TileParams.OneArrowUp(), out var usual, out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddCoin(usual.Position);

        // Act + Assert - составной ход с монетой через стрелку доступен только обычному пирату
        AssertCoinMovesNotForMissioner(game, usual, missioner, new Position(2, 3));
    }

    [Fact]
    public void MissionerOpensRumBarrel_Turn_FallsAndSkipsNextTurn()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.RumBarrel(), out var missioner);

        // Act - миссионер открывает бочку с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер спился и пропускает следующий ход команды
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 2), missioner.Position);
        Assert.True(missioner.IsFallen);
        Assert.True(missioner.IsDrunk);

        // обычный пират делает ход - в конце хода миссионер трезвеет
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        Assert.False(missioner.IsDrunk);

        // Act - спившийся миссионер носит монеты как обычный пират
        game.AddCoin(new TilePosition(2, 2));
        var moves = game.GetAvailableMoves();

        // Assert
        Assert.Contains(moves, m => m.From == new TilePosition(2, 2) && m.WithCoin);
    }

    [Fact]
    public void FallenMissioner_GetAvailableMoves_ReturnAttackMoves()
    {
        // Arrange - спившийся миссионер и враг на соседней клетке
        var game = CreateGameWithMissioner(TileParams.RumBarrel(), out var missioner);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        Assert.True(missioner.IsFallen);
        Assert.False(missioner.IsDrunk);

        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - спившийся миссионер атакует как обычный пират
        Assert.Contains(moves, m => m.From == new TilePosition(2, 2) &&
                                    m.To.Position == new Position(2, 3));
    }

    [Fact]
    public void MissionerOnRespawnFort_GetAvailableMoves_ReturnNoRespawnMove()
    {
        // Arrange - миссионер на деревне
        var game = CreateGameWithMissioner(TileParams.RespawnFort(), out var missioner);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);
        Assert.Equal(new TilePosition(2, 2), missioner.Position);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - миссионер не может выставить нового пирата на деревне
        Assert.DoesNotContain(moves, m => m.WithRespawn);
    }

    [Fact]
    public void MissionerOnSpinning_GetAvailableMoves_ReturnNoBottleExitMoves()
    {
        // Arrange - миссионер на горе, у команды есть бутылка с ромом
        var game = CreateGameWithMissioner(TileParams.SpinningMount(), out var missioner);
        game.Board.Teams[0].RumBottles = 1;

        // миссионер заходит на гору
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);
        Assert.Equal(new TilePosition(2, 2, 4), missioner.Position);

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 2, 4))
            .ToList();

        // Assert - доступен только свободный спуск на уровень вниз,
        // за бутылку с ромом миссионер в одиночку не уходит
        var stepDown = Assert.Single(missionerMoves);
        Assert.Equal(new TilePosition(2, 2, 3), stepDown.To);
        Assert.False(stepDown.WithRumBottle);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void RumOnMissioner_ExtraTurn_FridayMovesAvailableAndBottleMovesBlocked()
    {
        // Arrange - миссионер на горе, обычный пират на соседней клетке,
        // свой Пятница на нижнем уровне той же горы
        var game = CreateGameWithMissioner(TileParams.SpinningMount(), out var missioner);
        game.Board.Teams[0].RumBottles = 2;

        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);
        Assert.Equal(new TilePosition(2, 2, 4), missioner.Position);

        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        game.AddOwnTeamPirate(new TilePosition(2, 2, 2), PirateType.Friday);

        // Act - используем бутылку на миссионере
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnMissioner);
        Assert.Equal(new TilePosition(2, 1), rumMove.From);
        Assert.Equal(new TilePosition(2, 2, 4), rumMove.To);

        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove));

        // Assert - бутылка потрачена, миссионер спился,
        // очередь хода не меняется - та же команда ходит снова
        Assert.True(missioner.IsFallen);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Equal(turnNumberBefore, game.TurnNumber);

        // в дополнительном ходе Пятнице доступны его обычные ходы -
        // выход с вертушки сразу, без бутылки с ромом
        var extraMoves = game.GetAvailableMoves();
        Assert.Contains(extraMoves, m => m.From == new TilePosition(2, 2, 2) &&
                                         m.To == new TilePosition(2, 1) &&
                                         !m.WithRumBottle);

        // а ходы за бутылку с ромом в дополнительном ходе недоступны никому
        Assert.DoesNotContain(extraMoves, m => m.WithRumBottle);
        Assert.DoesNotContain(extraMoves, m => m.WithRumOnMissioner);

        // Act - дополнительный ход: обычный пират возвращается на корабль
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 0));
        Assert.Equal(turnNumberBefore + 1, game.TurnNumber);

        // Assert - после дополнительного хода очередь ушла дальше,
        // спившийся миссионер с вертушки выходит уже за бутылку
        var nextMoves = game.GetAvailableMoves();
        Assert.Contains(nextMoves, m => m.From == new TilePosition(2, 2, 4) && m.WithRumBottle);
    }

    [Fact]
    public void MissionerOpensTwoRumBottles_Turn_FallsAndSecondBottleGoesToTeam()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.RumBottle(2), out var missioner);

        // Act - миссионер открывает две бутылки с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер выпил одну бутылку и спился, вторая ушла в запас команды, клетка использована
        Assert.Null(game.Board.DeadPirates);
        Assert.True(missioner.IsFallen);
        Assert.Equal(new TilePosition(2, 2), missioner.Position);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(TileType.RumBottle, rumTile.Type);
        Assert.True(rumTile.Used);
    }

    [Fact]
    public void MissionerOpensThreeRumBottles_Turn_FallsAndTwoBottlesGoToTeam()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.RumBottle(3), out var missioner);

        // Act - миссионер открывает три бутылки с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер выпил одну бутылку и спился, остальные две ушли в запас команды
        Assert.Null(game.Board.DeadPirates);
        Assert.True(missioner.IsFallen);
        Assert.Equal(2, game.Board.Teams[0].RumBottles);
        Assert.True(game.Board.Map[2, 2].Used);

        // Act - обычный пират заходит на использованную клетку с ромом
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));

        // Assert - бутылки второй раз не начисляются
        Assert.Equal(2, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void MissionerOpensRumBottlesInTwoPlayersInTeamMode_Turn_BottlesGoToBothAlliedTeams()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники, рядом с местом высадки две бутылки с ромом
        var game = CreateTwoPlayersInTeamGame(5, new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.RumBottle(2),
        });

        // команда 0 высаживается на берег, миссионер присоединяется к её пирату
        SetMoveAndTurn(game, new TilePosition(2, 0), new TilePosition(2, 1));
        game.AddPirate(0, new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // Act - доходим до хода команды 0, миссионер открывает бутылки с ромом
        for (var i = 0; i < 3; i++)
        {
            if (game.CurrentPlayer is IHumanPlayer humanPlayer)
                humanPlayer.SetMove(0, null);
            game.Turn();
        }
        Assert.Equal(0, game.CurrentTeamId);
        SetMoveAndTurn(game, new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер выпил одну бутылку и спился, вторая ушла в запас обеих команд альянса
        Assert.Null(game.Board.DeadPirates);
        Assert.True(missioner.IsFallen);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Equal(1, game.Board.Teams[2].RumBottles);
        Assert.Equal(0, game.Board.Teams[1].RumBottles);
        Assert.Equal(0, game.Board.Teams[3].RumBottles);
        Assert.True(game.Board.Map[2, 2].Used);
    }

    [Fact]
    public void MissionerOpensOneRumBottle_Turn_FallsAndNoBottlesLeft()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.RumBottle(), out var missioner);

        // Act - миссионер открывает бутылку с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер выпил единственную бутылку и спился
        Assert.True(missioner.IsFallen);
        Assert.Equal(new TilePosition(2, 2), missioner.Position);
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(1, rumTile.Code);
        Assert.True(rumTile.Used);
    }

    [Fact]
    public void MissionerNearRum_GetAvailableMoves_ReturnNoMovesToRum()
    {
        // Arrange - бочка с ромом и бутылки на центральной линии
        var game = CreateGameWithMissioner(TileParams.RumBottle(2), out _);
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(3, 2));

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - на закрытую клетку зайти можно, на открытый ром нельзя
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(1, 2));
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(2, 2));
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(3, 2));
    }

    [Fact]
    public void MissionerNearEmptyRumBottles_GetAvailableMoves_ReturnMoveToRumBottles()
    {
        // Arrange - бутылки с ромом уже забрали
        var game = CreateGameWithMissioner(TileParams.RumBottle(2), out var missioner);
        game.Board.OpenTile(new Position(2, 2));
        game.Board.Map[2, 2].Used = true;

        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.From == new TilePosition(2, 1) && m.To.Position == new Position(2, 2));

        // Act - миссионер заходит на пустую клетку с бутылками
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 2), missioner.Position);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MissionerOpensPassThroughToOpenRum_Turn_MissionerFallsInsteadOfDying(bool passThroughIsIce, bool rumIsBarrel)
    {
        // Arrange - миссионер рядом с закрытой стрелкой или льдом,
        // единственное продолжение хода с них - уже открытая клетка с ромом
        TileParams passThroughTile = passThroughIsIce ? TileParams.Ice() : TileParams.OneArrowUp();
        TileParams rumTile = rumIsBarrel ? TileParams.RumBarrel() : TileParams.RumBottle();
        var game = CreateGameWithMissioner(passThroughTile, out var missioner, rumTile);
        game.Board.OpenTile(new Position(2, 3));

        // Act - миссионер открывает стрелку или лёд
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер жив, стрелка или лёд заносит его на ром - это его единственный ход
        Assert.Contains(missioner, game.Board.Teams[0].Pirates);
        var forcedMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(2, 2), forcedMove.From);
        Assert.Equal(new TilePosition(2, 3), forcedMove.To);

        // Act - единственный вынужденный ход: на клетку с ромом
        game.Turn();

        // Assert - миссионер спился, а не погиб
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 3), missioner.Position);
        Assert.True(missioner.IsFallen);
        Assert.Equal(rumIsBarrel, missioner.IsDrunk);

        // Act - обычный пират делает ход
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));

        // Assert - игра продолжается, миссионер больше не пьян
        Assert.False(missioner.IsDrunk);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenPassThroughToOpenRum_GetAvailableMoves_ReturnNoMoveForMissioner(bool passThroughIsIce)
    {
        // Arrange - открытая стрелка или лёд с места высадки ведут на открытую бочку с ромом
        TileParams passThroughTile = passThroughIsIce ? TileParams.Ice() : TileParams.OneArrowUp();
        var game = CreateGameWithMissioner(passThroughTile, out var missioner, TileParams.RumBarrel());
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == missioner.Position)
            .ToList();

        // Assert - по уже открытой стрелке или льду на ром миссионер не выбирается,
        // на закрытые клетки рядом заходит
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(1, 2));
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(2, 2));
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(2, 3));
    }

    [Fact]
    public void MissionerOpensArrowWithRumAmongExits_Turn_RumExitNotOffered()
    {
        // Arrange - миссионер открывает стрелку: три её выхода ведут на закрытые клетки,
        // четвёртый - на открытую бочку с ромом
        var game = CreateGameWithMissioner(
            TileParams.FourArrowsPerpendicular(), out var missioner, TileParams.RumBarrel());
        game.Board.OpenTile(new Position(2, 3));

        // Act - миссионер открывает стрелку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - выход на ром не предлагается, остальные выходы доступны
        Assert.Equal(new TilePosition(2, 2), missioner.Position);
        var moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.From == missioner.Position && m.To.Position == new Position(2, 3));
        Assert.Contains(moves, m => m.From == missioner.Position && m.To.Position == new Position(1, 2));
        Assert.Contains(moves, m => m.From == missioner.Position && m.To.Position == new Position(2, 1));
        Assert.Contains(moves, m => m.From == missioner.Position && m.To.Position == new Position(3, 2));

        // Act - миссионер уходит другим выходом
        game.SetMoveAndTurn(missioner.Position, new TilePosition(2, 1));

        // Assert - миссионер жив и остался в обычном состоянии
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 1), missioner.Position);
        Assert.False(missioner.IsFallen);
    }

    [Fact]
    public void MissionerOpensHorse_GetAvailableMoves_ReturnNoLandingOnRum()
    {
        // Arrange - карта 7x7: миссионер открывает коня,
        // один из его прыжков ведёт на открытую бочку с ромом
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(4, 1)] = TileParams.Horse(),
            [new Position(2, 2)] = TileParams.RumBarrel(),
        });
        var game = new TestGame(map, 7);
        game.SetMoveAndTurn(3, 1);
        game.AddOwnTeamPirate(new TilePosition(3, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.Board.OpenTile(new Position(2, 2));

        // Act - миссионер открывает коня
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(4, 1), missioner);

        // Assert - посадка на ром не предлагается, остальные прыжки доступны
        Assert.Equal(new TilePosition(4, 1), missioner.Position);
        var moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.From == missioner.Position && m.To.Position == new Position(2, 2));
        Assert.Contains(moves, m => m.From == missioner.Position && m.To.Position == new Position(3, 3));
        Assert.Contains(moves, m => m.From == missioner.Position && m.To.Position == new Position(5, 3));
    }

    [Fact]
    public void MissionerSearchesRumBottlesByLighthouse_Turn_MissionerStaysNormalAndBottlesStayOnTile()
    {
        // Arrange - миссионер на маяке, рядом две бутылки с ромом
        var game = CreateGameWithMissionerOnLighthouse(TileParams.RumBottle(2), TileParams.Empty(), out var missioner);

        // Act - миссионер смотрит маяком бутылки и остальные клетки
        ViewAllTilesByLighthouse(game, missioner);

        // Assert - бутылки открыты, но остались на клетке, миссионер жив и в обычном состоянии
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(TileType.RumBottle, rumTile.Type);
        Assert.Equal(2, rumTile.Code);
        Assert.False(rumTile.Used);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Null(game.Board.DeadPirates);
        Assert.False(missioner.IsFallen);
        Assert.Equal(new TilePosition(2, 1), missioner.Position);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void MissionerNearBottlesOpenedByLighthouse_GetAvailableMoves_ReturnNoMoveToBottles()
    {
        // Arrange - бутылки с ромом открыты маяком, миссионер стоит на маяке рядом
        var game = CreateGameWithMissionerOnLighthouse(TileParams.RumBottle(2), TileParams.Empty(), out var missioner);
        ViewAllTilesByLighthouse(game, missioner);

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == missioner.Position)
            .ToList();

        // Assert - на бутылки хода нет, на соседние пустые клетки есть
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(2, 2));
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(1, 2));
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(3, 2));
    }

    [Fact]
    public void MissionerOnAirplaneOpenedByLighthouse_GetAvailableMoves_ReturnNoFlightToBottles()
    {
        // Arrange - маяком открыты бутылки с ромом слева от места высадки и самолёт в центре карты
        var game = CreateGameWithMissionerOnLighthouse(TileParams.Airplane(), TileParams.RumBottle(2), out var missioner);
        ViewAllTilesByLighthouse(game, missioner);

        // Act - миссионер заходит на неиспользованный самолёт
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - перелёт на бутылки не предлагается,
        // остаться на самолёте и улететь на другие клетки можно
        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithAirplaneStay);
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(1, 2));
        Assert.Contains(moves, m => m.To.Position == new Position(3, 2));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void MissionerOpensPassThroughToBottlesOpenedByLighthouse_Turn_MissionerFallsAndRemainingBottlesGoToTeam(
        bool passThroughIsIce, int bottles)
    {
        // Arrange - миссионер на маяке, за маяком закрытая стрелка или лёд,
        // единственное продолжение хода с них - бутылки с ромом, открытые маяком, их ещё никто не брал
        TileParams passThroughTile = passThroughIsIce ? TileParams.Ice() : TileParams.OneArrowUp();
        var game = CreateGameWithMissionerOnLighthouseBeforeClosedPassThrough(passThroughTile, bottles, out var missioner);

        // Act - миссионер открывает стрелку или лёд
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 2), missioner);

        // Assert - миссионер жив, стрелка или лёд заносит его на бутылки - это его единственный ход
        Assert.Contains(missioner, game.Board.Teams[0].Pirates);
        var forcedMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(3, 2), forcedMove.From);
        Assert.Equal(new TilePosition(3, 3), forcedMove.To);

        // Act - единственный вынужденный ход: на бутылки
        game.Turn();

        // Assert - миссионер выпил одну бутылку и спился, остальные ушли в запас команды,
        // бутылок на клетке не остаётся
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(3, 3), missioner.Position);
        Assert.True(missioner.IsFallen);
        Assert.Equal(bottles - 1, game.Board.Teams[0].RumBottles);
        Assert.True(game.Board.Map[3, 3].Used);

        // Act - обычный пират делает ход
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(3, 1));

        // Assert - игра продолжается, миссионер не пьян
        Assert.False(missioner.IsDrunk);
    }

    [Fact]
    public void MissionerOpensArrowToBottlesOpenedByLighthouseInTwoPlayersInTeamMode_Turn_BottlesGoToBothAlliedTeams()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники: маяк в месте высадки,
        // за ним закрытая стрелка, за стрелкой две бутылки с ромом
        var game = CreateTwoPlayersInTeamGame(7, new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.Lighthouse(),
            [new Position(3, 2)] = TileParams.OneArrowUp(),
            [new Position(3, 3)] = TileParams.RumBottle(2),
        });

        // команда 0 высаживается на маяк и смотрит маяком бутылки и три клетки в стороне от стрелки,
        // миссионер присоединяется к её пирату
        SetMoveAndTurn(game, new TilePosition(3, 0), new TilePosition(3, 1));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(3, 3));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(1, 2));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(2, 1));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(2, 2));
        game.AddPirate(0, new TilePosition(3, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // Act - доходим до хода команды 0, миссионер открывает стрелку
        for (var i = 0; i < 3; i++)
        {
            if (game.CurrentPlayer is IHumanPlayer humanPlayer)
                humanPlayer.SetMove(0, null);
            game.Turn();
        }
        Assert.Equal(0, game.CurrentTeamId);
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(3, 2), missioner);

        // единственный вынужденный ход ведёт миссионера на бутылки
        var forcedMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(3, 3), forcedMove.To);
        SetMoveAndTurn(game, new TilePosition(3, 2), new TilePosition(3, 3));

        // Assert - миссионер выпил одну бутылку и спился, вторая ушла в запас обеих команд альянса
        Assert.Null(game.Board.DeadPirates);
        Assert.True(missioner.IsFallen);
        Assert.Equal(new TilePosition(3, 3), missioner.Position);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Equal(1, game.Board.Teams[2].RumBottles);
        Assert.True(game.Board.Map[3, 3].Used);
    }

    [Fact]
    public void MissionerComesToTrap_Turn_MissionerTrapped()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.Trap(), out var missioner);

        // Act - миссионер открывает ловушку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер в обычном состоянии попадает в ловушку
        // и не может выйти из неё даже за бутылку с ромом
        Assert.True(missioner.IsInTrap);
        game.Board.Teams[0].RumBottles = 1;

        var moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.From == new TilePosition(2, 2));
        Assert.DoesNotContain(moves, m => m.WithRumBottle);
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void MissionerComesToCannibal_Turn_MissionerDies()
    {
        // Arrange
        var game = CreateGameWithMissioner(TileParams.Cannibal(), out var missioner);

        // Act - миссионер заходит к людоеду
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - миссионер в обычном состоянии гибнет, как обычный пират
        Assert.Equal(PirateType.Missioner, game.Board.DeadPirates.Single().Type);
        Assert.DoesNotContain(missioner, game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void PiratesNearMissioner_HasBottle_RumOnMissionerMoveExists()
    {
        // Arrange - миссионер в обычном состоянии, у команды есть бутылка
        var game = CreateGameWithMissioner(TileParams.Empty(), out _);
        game.Board.Teams[0].RumBottles = 1;

        // Act - пират с корабля рядом с клеткой миссионера может потратить бутылку
        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnMissioner &&
                                    m.From == new TilePosition(2, 0) &&
                                    m.To == new TilePosition(2, 1));

        // высадка на клетку миссионера - координаты источника и цели совпадают
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));

        moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnMissioner &&
                                    m.From == new TilePosition(2, 1) &&
                                    m.To == new TilePosition(2, 1));
    }

    [Fact]
    public void NoBottleOrPirateFarFromMissioner_GetAvailableMoves_ReturnNoRumOnMissionerMove()
    {
        // Arrange - у команды нет бутылок
        var game = CreateGameWithMissioner(TileParams.Empty(), out _);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);

        // Arrange - пират в двух клетках от миссионера
        var farGame = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        farGame.Turn();
        farGame.Board.OpenTile(new Position(2, 3));
        farGame.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Missioner);
        farGame.Board.Teams[0].RumBottles = 1;

        // Act
        moves = farGame.GetAvailableMoves();

        // Assert - с соседней клетки бутылку на миссионера потратить нельзя
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void RumOnEnemyMissioner_Turn_EnemyMissionerFallsAndTeamGetsExtraTurn()
    {
        // Arrange - миссионер противника рядом с нашим пиратом
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        var enemyMissioner = game.Board.Teams[1].Pirates.Single();
        game.Board.Teams[0].RumBottles = 1;

        // Act - бутылку можно потратить и на чужого миссионера
        var moves = game.GetAvailableMoves();
        var rumMove = Assert.Single(moves, m => m.WithRumOnMissioner);
        Assert.Equal(new TilePosition(2, 1), rumMove.From);
        Assert.Equal(new TilePosition(2, 2), rumMove.To);

        // обычного миссионера атаковать нельзя - такого хода нет
        Assert.DoesNotContain(moves, m => !m.WithRumOnMissioner && m.To.Position == new Position(2, 2));

        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove));

        // Assert - чужой миссионер спился, бутылка потрачена,
        // наша команда получила ещё один ход
        Assert.True(enemyMissioner.IsFallen);
        Assert.Equal(1, enemyMissioner.TeamId);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(turnNumberBefore, game.TurnNumber);
    }

    [Fact]
    public void RumOnMissionerInTwoPlayersInTeamMode_Turn_BottlesSpentInBothAlliedTeams()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники
        IPlayer[] players =
        [
            new HumanPlayer(1, "HumanPlayer1"),
            new HumanPlayer(2, "HumanPlayer2"),
            new HumanPlayer(3, "HumanPlayer3"),
            new HumanPlayer(4, "HumanPlayer4"),
        ];
        var map = new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Empty(), TileParams.Empty());
        var gameRequest = new GameRequest(5, map, players, GameModeType.TwoPlayersInTeam, 1);
        var game = new Game(gameRequest);

        // команда 0 высаживается на берег, миссионер присоединяется к её пирату
        game.Turn();
        game.AddPirate(0, new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // у альянса одна бутылка - запас синхронизирован у обеих команд, как при находке на карте
        game.Board.Teams[0].RumBottles = 1;
        game.Board.Teams[2].RumBottles = 1;

        // Act - доходим до хода команды 0
        for (var i = 0; i < 3; i++)
        {
            if (game.CurrentPlayer is IHumanPlayer humanPlayer)
                humanPlayer.SetMove(0, null);
            game.Turn();
        }
        Assert.Equal(0, game.CurrentTeamId);

        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnMissioner);
        if (game.CurrentPlayer is IHumanPlayer currentHumanPlayer)
            currentHumanPlayer.SetMove(moves.IndexOf(rumMove), null);
        game.Turn();

        // Assert - бутылка потрачена из общего запаса альянса: у обеих команд по нулям
        Assert.True(missioner.IsFallen);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(0, game.Board.Teams[2].RumBottles);
    }

    [Fact]
    public void UseRumOnMissionerAction_WhenOnlyAllyHasBottle_Act_SpendsAllyBottle()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники
        IPlayer[] players =
        [
            new HumanPlayer(1, "HumanPlayer1"),
            new HumanPlayer(2, "HumanPlayer2"),
            new HumanPlayer(3, "HumanPlayer3"),
            new HumanPlayer(4, "HumanPlayer4"),
        ];
        var map = new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Empty(), TileParams.Empty());
        var gameRequest = new GameRequest(5, map, players, GameModeType.TwoPlayersInTeam, 1);
        var game = new Game(gameRequest);

        game.Turn();
        game.AddPirate(0, new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);

        // у команды 0 бутылок нет, единственная бутылка у команды-союзника
        game.Board.Teams[2].RumBottles = 1;

        // Act - тратим бутылку союзника на миссионера
        new UseRumOnMissionerAction(missioner.Id).Act(game, usual);

        // Assert - бутылка союзника потрачена, счётчики не ушли в минус
        Assert.True(missioner.IsFallen);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(0, game.Board.Teams[2].RumBottles);
    }

    [Fact]
    public void BenGunnCanUseRumOnMissioner_FridayCanNot()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.KillPirate(game.Board.Teams[0].Pirates.Single());

        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Missioner);
        game.Board.Teams[0].RumBottles = 1;

        // Act - Бен Ганн на соседней клетке
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.BenGunn);
        var bengunn = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.BenGunn);

        var moves = game.GetAvailableMoves();

        // Assert - Бен Ганн может потратить бутылку на миссионера
        Assert.Contains(moves, m => m.WithRumOnMissioner && m.From == new TilePosition(2, 1));
        Assert.True(game.Board.CanMakeMove(bengunn, moves.Single(m => m.WithRumOnMissioner)));

        // Act - убираем Бен Ганна, на его место приходит Пятница
        game.KillPirate(bengunn);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);

        moves = game.GetAvailableMoves();

        // Assert - Пятница не может потратить бутылку на миссионера
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void EnemyMissionerInWater_PirateWithCoinOnArrow_GetAvailableMoves_ReturnNoCoinDive()
    {
        // Arrange - стрелка ведёт в воду, наш пират стоит на стрелке с монетой
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 3)] = TileParams.OneArrowUp(),
        });
        var game = new TestGame(map);

        game.Turn();
        game.Board.OpenTile(new Position(2, 3));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Usual);
        game.AddCoin(new TilePosition(2, 3));
        var diver = game.Board.Teams[0].Pirates.Single(p => p.Position == new TilePosition(2, 3));

        // Assert - пока вода свободна, нырок по стрелке доступен с монетой и без монеты
        var moves = game.GetAvailableMoves()
            .Where(m => m.From == diver.Position)
            .ToList();
        Assert.Contains(moves, m => m.To.Position == new Position(2, 4) && m.WithCoin);
        Assert.Contains(moves, m => m.To.Position == new Position(2, 4) && !m.WithCoin && !m.WithBigCoin);

        // Act - в воде миссионер противника в обычном состоянии
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4), type: PirateType.Missioner);

        moves = game.GetAvailableMoves()
            .Where(m => m.From == diver.Position)
            .ToList();

        // Assert - обычного миссионера нельзя атаковать даже с монетой: хода в воду нет
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(2, 4));
    }

    [Fact]
    public void EnemyMissionerInWater_PirateWithCoinNearCannon_GetAvailableMoves_ReturnNoCannonMove()
    {
        // Arrange - обычный пират с монетой в месте высадки, рядом открытая пушка,
        // она выстреливает в воду над островом
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(1, 2)] = TileParams.Cannon(DirectionType.Up),
        });
        var game = new TestGame(map);

        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.AddCoin(new TilePosition(2, 1));

        // Assert - пока вода в месте приводнения свободна, выстрел пушкой доступен с монетой и без монеты
        var cannonMoves = game.GetAvailableMoves()
            .Where(m => m.To.Position == new Position(1, 2))
            .ToList();
        Assert.Contains(cannonMoves, m => m.WithCoin);
        Assert.Contains(cannonMoves, m => !m.WithCoin && !m.WithBigCoin);

        // Act - в воде в месте приводнения миссионер противника в обычном состоянии
        game.AddEnemyTeamAndPirate(new TilePosition(1, 3), type: PirateType.Missioner);

        // Assert - обычного миссионера нельзя атаковать даже с монетой: хода на пушку нет
        Assert.DoesNotContain(game.GetAvailableMoves(), m => m.To.Position == new Position(1, 2));
    }

    [Fact]
    public void FallenMissioner_GetAvailableMoves_ReturnNoRumOnMissionerMove()
    {
        // Arrange - миссионер уже спился
        var game = CreateGameWithMissioner(TileParams.RumBarrel(), out var missioner);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);
        Assert.True(missioner.IsFallen);

        game.Board.Teams[0].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - на спившегося миссионера бутылку тратить нельзя
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void CannabisActive_GetAvailableMoves_ReturnNoRumOnMissionerMove()
    {
        // Arrange - миссионер и пират рядом, ход за чужую команду
        var game = CreateGameWithMissioner(TileParams.Cannabis(), out _);
        game.Board.Teams[0].RumBottles = 1;

        // обычный пират высаживается и заходит на хи-хи траву
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - во время действия травы бутылку на миссионера потратить нельзя
        Assert.DoesNotContain(moves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void TrappedPirateNearMissioner_GetAvailableMoves_ReturnRumOnMissionerMove()
    {
        // Arrange - обычный пират в ловушке рядом с миссионером
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Trap(),
            TileParams.Empty()
        ));

        // высадка с корабля и заход в ловушку
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        var trapped = game.Board.Teams[0].Pirates.Single();
        Assert.True(trapped.IsInTrap);

        // миссионер на соседней клетке
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.Board.Teams[0].RumBottles = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - пират в ловушке может потратить бутылку на миссионера
        var rumMove = Assert.Single(moves, m => m.WithRumOnMissioner);
        Assert.Equal(new TilePosition(2, 2), rumMove.From);
        Assert.Equal(new TilePosition(2, 1), rumMove.To);
        Assert.Equal(missioner.Id, rumMove.TargetPirateId);
        Assert.True(game.Board.CanMakeMove(trapped, rumMove));
    }

    [Fact]
    public void DrunkPirateUsesRumOnMissioner_Turn_MissionerFallsAndTeamGetsExtraTurn()
    {
        // Arrange - обычный пират на бочке с ромом, миссионер на соседней клетке, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.RumBarrel(),
            TileParams.Empty()
        ), piratesPerPlayer: 2);

        // высадка с корабля и заход на бочку
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        var drunk = game.Board.Teams[0].Pirates.Single(p => p.IsDrunk);

        // миссионер на соседней клетке
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.Board.Teams[0].RumBottles = 1;

        // Act - пьяный пират тратит бутылку на миссионера
        var moves = game.GetAvailableMoves();
        var rumMove = Assert.Single(moves, m => m.From == new TilePosition(2, 2));
        Assert.True(rumMove.WithRumOnMissioner);
        Assert.Equal(missioner.Id, rumMove.TargetPirateId);

        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove), drunk.Id);

        // Assert - миссионер спился, бутылка потрачена, пират остался пьяным,
        // очередь хода не меняется - та же команда ходит снова
        Assert.True(missioner.IsFallen);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.True(drunk.IsDrunk);
        Assert.Equal(turnNumberBefore, game.TurnNumber);

        // Act - дополнительный ход: второй пират высаживается
        game.SetMoveAndTurn(2, 1);

        // Assert - после дополнительного хода очередь ушла дальше, пьяный протрезвел
        Assert.Equal(turnNumberBefore + 1, game.TurnNumber);
        Assert.False(drunk.IsDrunk);
    }

    [Fact]
    public void FallenMissionerNearMissioner_GetAvailableMoves_ReturnRumOnMissionerMove()
    {
        // Arrange - спившийся миссионер на бочке, обычный пират в месте высадки,
        // у команды бутылка
        var game = CreateGameWithMissioner(TileParams.RumBarrel(), out var fallen);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), fallen);
        Assert.True(fallen.IsFallen);

        game.SetMoveAndTurn(2, 1);
        Assert.False(fallen.IsDrunk);

        // обычный миссионер рядом со спившимся, в двух клетках от обычного пирата
        game.Board.OpenTile(new Position(2, 3));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p is { Type: PirateType.Missioner, IsFallen: false });
        game.Board.Teams[0].RumBottles = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - спившийся миссионер играет как обычный пират
        // и может потратить бутылку на другом миссионере
        var rumMove = Assert.Single(moves, m => m.WithRumOnMissioner);
        Assert.Equal(new TilePosition(2, 2), rumMove.From);
        Assert.Equal(new TilePosition(2, 3), rumMove.To);
        Assert.Equal(missioner.Id, rumMove.TargetPirateId);
        Assert.True(game.Board.CanMakeMove(fallen, rumMove));
    }

    [Fact]
    public void TrappedPirateNearEnemyMissioner_NoUsualMoves_GetAvailableMoves_ReturnNoRumOnMissionerMove()
    {
        // Arrange - обычный пират в ловушке, рядом миссионер противника, у команды бутылка:
        // других ходов, кроме выходов из ловушки за бутылку, у команды нет
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Trap(),
            TileParams.Empty()
        ));

        // высадка с корабля и заход в ловушку
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        Assert.True(game.Board.Teams[0].Pirates.Single().IsInTrap);

        // миссионер противника на соседней клетке
        game.Board.OpenTile(new Position(1, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 2), type: PirateType.Missioner);
        game.Board.Teams[0].RumBottles = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - за бутылку предлагаются только выходы из ловушки:
        // обычных ходов у команды нет, тратить бутылку на миссионера нельзя
        Assert.NotEmpty(moves);
        Assert.All(moves, m => Assert.True(m.WithRumBottle));

        // Arrange - на корабль встаёт второй пират
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Usual);

        // Act
        moves = game.GetAvailableMoves();

        // Assert - у команды появились обычные ходы, ром на миссионера предлагается
        Assert.Contains(moves, m => m.WithRumBottle);
        Assert.Contains(moves, m => m.WithRumOnMissioner);
        Assert.Contains(moves, m => !m.WithRumBottle && !m.WithRumOnMissioner);
    }

    [Fact]
    public void AfterRumOnFriday_GetAvailableMoves_ReturnNoRumOnMissionerMove()
    {
        // Arrange - миссионер и Пятница рядом с пиратом, у команды две бутылки
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.AddOwnTeamPirate(new TilePosition(1, 2), PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Friday);
        game.Board.Teams[0].RumBottles = 2;

        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnMissioner);

        // Act - используем бутылку на Пятнице
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        game.Turn(moves.IndexOf(rumMove));

        // Act - дополнительный ход после использования рома на Пятнице
        var extraMoves = game.GetAvailableMoves();

        // Assert - бутылка осталась, но в дополнительном ходе потратить её на миссионера нельзя
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Contains(extraMoves, m => m.WithRumOnMissioner == false);
        Assert.DoesNotContain(extraMoves, m => m.WithRumOnMissioner);
    }

    [Fact]
    public void ShipMoves_GetAvailableMoves_DoNotTargetSwimmingMissioner()
    {
        // Arrange - миссионер противника плывёт рядом с нашим кораблём
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 0), type: PirateType.Missioner);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - корабль не может задеть миссионера в обычном состоянии:
        // хода на клетку миссионера нет, второй сдвиг корабля и высадка доступны
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(2, 0));
        Assert.Contains(moves, m => m.To.Position == new Position(4, 0));
        Assert.Contains(moves, m => m.To.Position == new Position(3, 1));
        Assert.Contains(game.Board.Teams[1].Pirates, p => p.Type == PirateType.Missioner);
    }

    [Fact]
    public void MoveToEnemyShip_CanMakeMove_FalseForMissioner()
    {
        // Arrange - миссионер и обычный пират на берегу рядом с чужим кораблём
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7);
        game.Board.OpenTile(new Position(3, 5));
        game.AddEnemyTeamAndPirate(new TilePosition(3, 5));

        // высадка с корабля на берег
        game.SetMoveAndTurn(3, 1);
        game.AddOwnTeamPirate(new TilePosition(3, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);

        // Act - ход на клетку чужого корабля (обычный пират от такого хода погибает)
        var moveToEnemyShip = new Move(new TilePosition(3, 1), new TilePosition(3, 6), null);

        // Assert - миссионеру в обычном состоянии такой ход не предлагается
        Assert.False(game.Board.CanMakeMove(missioner, moveToEnemyShip));
        Assert.True(game.Board.CanMakeMove(usual, moveToEnemyShip));
    }

    [Fact]
    public void ShipAttackMove_CanMakeMove_FalseForMissioner()
    {
        // Arrange - наш корабль, рядом вражеский пловец
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7, 2);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 0));
        var usual = game.Board.Teams[0].Pirates.First(p => p.Type == PirateType.Usual);

        // Act - сдвиг корабля на клетку с вражеским пловцом - это атака кораблём
        var shipAttackMove = new Move(new TilePosition(3, 0), new TilePosition(2, 0), null);

        // Assert - обычный пират может быть актёром такого хода
        Assert.True(game.Board.CanMakeMove(usual, shipAttackMove));
        Assert.Contains(game.GetAvailableMoves(), m => m.IsShipMoving && m.To.Position == new Position(2, 0));

        // Arrange - миссионер в обычном состоянии на нашем корабле
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // Assert - миссионер не может быть актёром такого хода,
        // а корабль с миссионером на борту не атакует - обычному пирату ход тоже не предлагается
        Assert.False(game.Board.CanMakeMove(missioner, shipAttackMove));
        Assert.False(game.Board.CanMakeMove(usual, shipAttackMove));
        Assert.DoesNotContain(game.GetAvailableMoves(), m => m.IsShipMoving && m.To.Position == new Position(2, 0));
    }

    [Fact]
    public void CannonFiresMissionerOnEnemyShip_Turn_MissionerDies()
    {
        // Arrange - пушка в месте высадки стреляет в чужой корабль
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.Cannon(DirectionType.Up),
        });
        var game = new TestGame(map, 7);

        // корабль противника сверху по центру
        game.Board.OpenTile(new Position(3, 5));
        game.AddEnemyTeamAndPirate(new TilePosition(3, 5));

        game.Board.OpenTile(new Position(3, 1));
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // Act - миссионер высаживается на пушку и случайно атакует чужой корабль
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(3, 1), missioner);

        // Assert - миссионер погиб
        Assert.Equal(PirateType.Missioner, game.Board.DeadPirates.Single().Type);
        Assert.Single(game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void MissionerNearCannonWithEnemyOnLanding_GetAvailableMoves_ReturnNoCannonMove()
    {
        // Arrange - пушка слева от миссионера, в воде в месте приземления пушки плывёт соперник
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(1, 2)] = TileParams.Cannon(DirectionType.Up),
        });
        var game = new TestGame(map);

        // высадка с корабля и возврат обычного пирата на корабль
        game.Turn();
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 0));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);

        // пушка на (1,2) стреляет вверх в воду на (1,3)
        game.Board.OpenTile(new Position(1, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 3));

        // Act
        var missionerMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - миссионеру доступны закрытые клетки и свой корабль,
        // а ход на пушку, которая перенесёт его на соперника, не предлагается
        Assert.Equal(3, missionerMoves.Count);
        Assert.DoesNotContain(missionerMoves, m => m.To.Position == new Position(1, 2));
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(2, 2));
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(3, 2));
        Assert.Contains(missionerMoves, m => m.To.Position == new Position(2, 0));
    }

    [Fact]
    public void MissionerNearCannonWithNoEnemyOnLanding_Turn_MissionerFliesToWater()
    {
        // Arrange - пушка слева от миссионера, место приземления пушки свободно
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(1, 2)] = TileParams.Cannon(DirectionType.Up),
        });
        var game = new TestGame(map);

        game.Turn();
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 0));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        game.Board.OpenTile(new Position(1, 2));

        // Act - миссионер заходит на пушку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(1, 2), missioner);

        // Assert - пушка перенесла миссионера в свободную воду, герой жив
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(1, 3), missioner.Position);
    }

    [Fact]
    public void MissionerOpensArrowToCannonWithEnemyOnLanding_Turn_MissionerDies()
    {
        // Arrange - за закрытой стрелкой миссионера открытая пушка,
        // в воде в месте приземления пушки плывёт соперник
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.OneArrowUp(),
            [new Position(2, 3)] = TileParams.Cannon(DirectionType.Left),
        });
        var game = new TestGame(map);

        game.Turn();
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 0));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // пушка на (2,3) стреляет влево в воду на (1,3)
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 3));

        // Act - миссионер открывает стрелку, которая ведёт только на пушку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), missioner);

        // Assert - ход на пушку единственный доступный, миссионер вынужден атаковать
        var forcedMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(2, 2), forcedMove.From);
        Assert.Equal(new TilePosition(2, 3), forcedMove.To);

        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(2, 3), missioner);

        // Assert - миссионер погиб, соперник в месте приземления пушки остался жив
        Assert.Equal(PirateType.Missioner, game.Board.DeadPirates.Single().Type);
        Assert.DoesNotContain(missioner, game.Board.Teams[0].Pirates);
        var enemy = game.Board.Teams[1].Pirates.Single();
        Assert.Equal(new TilePosition(1, 3), enemy.Position);
    }

    [Fact]
    public void CannonMoveToEnemyOnLanding_CanMakeMove_FalseForMissioner()
    {
        // Arrange - миссионер и обычный пират на одной клетке,
        // рядом открытая пушка, в воде в месте приземления плывёт соперник
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(1, 2)] = TileParams.Cannon(DirectionType.Up),
        });
        var game = new TestGame(map);

        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);

        game.Board.OpenTile(new Position(1, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 3));

        // Act - ход на пушку, которая перенесёт героя на соперника
        var cannonMove = new Move(new TilePosition(2, 1), new TilePosition(1, 2), null);

        // Assert - миссионеру в обычном состоянии такой ход не предлагается;
        // обычному пирату с клетки миссионера атаковать тоже нельзя - миссионер гасит атаки со своей клетки
        Assert.False(game.Board.CanMakeMove(missioner, cannonMove));
        Assert.False(game.Board.CanMakeMove(usual, cannonMove));
        Assert.DoesNotContain(game.GetAvailableMoves(), m => m.To.Position == new Position(1, 2));
    }

    [Fact]
    public void TilesPacks_ReplaceOneEmptyTileWithMissioner()
    {
        AssertPack(new ExtendedTilesPack(), 120, 10);
        AssertPack(new BasicTilesPack(), 117, 40, 0, 0);
        AssertPack(new BasicExpansionTilesPack(), 139, 40);
        AssertPack(new TreasuryIslandTilesPack(), 117, 18);
        // в несбалансированном наборе по пять миссионеров и Пятниц и нет пустых клеток
        AssertPack(new ImbalanceTilesPack(), 185, 0, 5, 5);

        // в этих наборах пустых клеток и героев нет
        AssertPack(new FastTilesPack(), 120, 0, 0, 0);
        AssertPack(new AllGoldTilesPack(), 117, 0, 0, 0);
    }

    [Fact]
    public void RandomMap_MissionerTile_Rotated()
    {
        // Arrange - направления клетки миссионера на случайных картах
        const int mapSize = 13;
        var directions = new List<DirectionType>();
        for (var mapId = 1; mapId <= 200; mapId++)
        {
            var randomMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Extended);
            directions.AddRange(GetAllLandPositions(mapSize)
                .Select(randomMap.GetNext)
                .Where(tile => tile.Type == TileType.Missioner)
                .Select(tile => tile.Direction));
        }

        // Assert - направление задаёт генератор случайно: встречаются все четыре поворота
        Assert.Equal(4, directions.Distinct().Count());
    }

    [Fact]
    public void TwoFridayTilesOnMap_OpenBothTiles_TwoFridaysJoinTeam()
    {
        // Arrange - на карте две клетки Пятницы
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(1, 2)] = TileParams.Friday(),
            [new Position(2, 3)] = TileParams.Friday(),
        });
        var game = new TestGame(map);

        // Act - последовательно открываем обе клетки обычным пиратом
        game.Turn();
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(1, 2));
        game.SetMoveAndTurn(new TilePosition(1, 2), new TilePosition(2, 3), game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual));

        // Assert - с каждой клетки к команде присоединился свой Пятница
        var fridays = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday).ToList();
        Assert.Equal(2, fridays.Count);
        Assert.Contains(fridays, p => p.Position == new TilePosition(1, 2));
        Assert.Contains(fridays, p => p.Position == new TilePosition(2, 3));
        Assert.Single(game.Board.Teams[0].Pirates, p => p.Type == PirateType.Usual);
    }

    [Fact]
    public void TwoMissionerTilesOnMap_OpenBothTiles_TwoMissionersJoinTeam()
    {
        // Arrange - на карте две клетки миссионера
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(1, 2)] = TileParams.Missioner(),
            [new Position(2, 3)] = TileParams.Missioner(),
        });
        var game = new TestGame(map);

        // Act - последовательно открываем обе клетки обычным пиратом
        game.Turn();
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(1, 2));
        game.SetMoveAndTurn(new TilePosition(1, 2), new TilePosition(2, 3), game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual));

        // Assert - с каждой клетки к команде присоединился свой миссионер, оба в обычном состоянии
        var missioners = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Missioner).ToList();
        Assert.Equal(2, missioners.Count);
        Assert.Contains(missioners, p => p.Position == new TilePosition(1, 2));
        Assert.Contains(missioners, p => p.Position == new TilePosition(2, 3));
        Assert.Single(game.Board.Teams[0].Pirates, p => p.Type == PirateType.Usual);
    }

    [Fact]
    public void ImbalancePack_ManyHeroTilesOnMap_GamesCreated()
    {
        // Arrange - в несбалансированном наборе по пять клеток Пятницы и миссионера
        const int mapSize = 13;
        var heroTilesMax = 0;
        for (var mapId = 1; mapId <= 20; mapId++)
        {
            var map = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Imbalance);
            heroTilesMax = Math.Max(
                heroTilesMax,
                GetAllLandPositions(mapSize).Count(p => map.GetNext(p).Type is TileType.Friday or TileType.Missioner));

            // Act + Assert - игра создаётся при любом числе клеток героев на карте
            var game = new TestGame(map, mapSize);
            Assert.Equal(mapSize, game.Board.MapSize);
        }

        // Assert - хотя бы на одной карте клеток героев больше одной
        Assert.True(heroTilesMax > 1);
    }

    [Fact]
    public void TwoNormalMissionersOnOneCell_GetAvailableMoves_ReturnRumMoveForEach()
    {
        // Arrange - два миссионера в обычном состоянии на одной клетке, рядом обычный пират с бутылкой
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioners = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Missioner).ToList();
        game.Board.Teams[0].RumBottles = 1;

        // Act
        var rumMoves = game.GetAvailableMoves().Where(m => m.WithRumOnMissioner).ToList();

        // Assert - движок предлагает отдельный ход на каждого миссионера
        Assert.Equal(2, rumMoves.Count);
        Assert.All(rumMoves, m => Assert.Equal(new TilePosition(2, 1), m.To));
        Assert.Contains(rumMoves, m => m.TargetPirateId == missioners[0].Id);
        Assert.Contains(rumMoves, m => m.TargetPirateId == missioners[1].Id);
    }

    [Fact]
    public void TwoNormalMissionersOnOneCell_TurnWithRumOnOne_OnlyTargetFalls()
    {
        // Arrange - два миссионера в обычном состоянии на одной клетке, рядом обычный пират с бутылкой
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioners = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Missioner).ToList();
        game.Board.Teams[0].RumBottles = 1;

        // Act - тратим бутылку на второго миссионера
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnMissioner && m.TargetPirateId == missioners[1].Id);
        game.Turn(moves.IndexOf(rumMove));

        // Assert - спился только выбранный миссионер
        Assert.True(missioners[1].IsFallen);
        Assert.False(missioners[0].IsFallen);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void TwoNormalMissionersOnNearCells_TurnWithRumOnOne_OnlyTargetFalls()
    {
        // Arrange - миссионер с обычным пиратом на одной клетке, второй миссионер на соседней, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Missioner);
        var missioners = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Missioner).ToList();
        game.Board.Teams[0].RumBottles = 1;

        // Act - движок предлагает ход на каждого миссионера, тратим бутылку на втором
        var moves = game.GetAvailableMoves();
        var rumMoves = moves.Where(m => m.WithRumOnMissioner).ToList();
        Assert.Equal(2, rumMoves.Count);
        Assert.Contains(rumMoves, m => m.To == new TilePosition(2, 1) && m.TargetPirateId == missioners[0].Id);
        Assert.Contains(rumMoves, m => m.To == new TilePosition(2, 2) && m.TargetPirateId == missioners[1].Id);
        var rumMove = rumMoves.Single(m => m.TargetPirateId == missioners[1].Id);
        game.Turn(moves.IndexOf(rumMove));

        // Assert - спился только выбранный миссионер
        Assert.True(missioners[1].IsFallen);
        Assert.False(missioners[0].IsFallen);
    }

    [Fact]
    public void OwnAndEnemyNormalMissioners_TurnWithRumOnEnemy_OnlyEnemyFalls()
    {
        // Arrange - свой миссионер с обычным пиратом на одной клетке, миссионер противника на соседней
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Missioner);
        var ownMissioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        var enemyMissioner = game.Board.Teams[1].Pirates.Single();
        game.Board.Teams[0].RumBottles = 1;

        // Act - оба миссионера могут быть целью, тратим бутылку на чужого
        var moves = game.GetAvailableMoves();
        var rumMoves = moves.Where(m => m.WithRumOnMissioner).ToList();
        Assert.Equal(2, rumMoves.Count);
        var rumMove = rumMoves.Single(m => m.TargetPirateId == enemyMissioner.Id);
        game.Turn(moves.IndexOf(rumMove));

        // Assert - спился только выбранный миссионер противника
        Assert.True(enemyMissioner.IsFallen);
        Assert.False(ownMissioner.IsFallen);
    }

    /// <summary>
    /// Игра, где миссионер стоит в месте высадки, обычный пират вернулся на корабль,
    /// центральная линия карты состоит из клеток middleLineTile,
    /// за ней - клетки topLineTile (по умолчанию пустые)
    /// </summary>
    private static TestGame CreateGameWithMissioner(
        TileParams middleLineTile, out Pirate missioner, TileParams? topLineTile = null)
    {
        var map = new ThreeTileMapGenerator(TileParams.Empty(), middleLineTile, topLineTile ?? TileParams.Empty());
        var game = new TestGame(map);

        // высадка с корабля открывает клетку в месте высадки, возвращаем пирата на корабль
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);

        missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        return game;
    }

    /// <summary>
    /// Игра на карте 5x5 (суша - крест из пяти клеток): маяк в месте высадки,
    /// в центре карты - клетка centerTile, слева - leftTile, наверху - монета,
    /// чтобы игра не закончилась открытием всей карты;
    /// миссионер высаживается с корабля на маяк, просмотры с маяка ещё не сделаны
    /// </summary>
    private static TestGame CreateGameWithMissionerOnLighthouse(
        TileParams centerTile, TileParams leftTile, out Pirate missioner)
    {
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 1)] = TileParams.Lighthouse(),
            [new Position(2, 2)] = centerTile,
            [new Position(1, 2)] = leftTile,
            [new Position(2, 3)] = TileParams.Coin(),
        });
        var game = new TestGame(map);
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Missioner);
        missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // высадка с корабля на маяк
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1), missioner);
        return game;
    }

    /// <summary>
    /// Посмотреть маяком все четыре оставшиеся клетки суши, начиная с центральной
    /// </summary>
    private static void ViewAllTilesByLighthouse(TestGame game, Pirate pirate)
    {
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), pirate);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(1, 2), pirate);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(3, 2), pirate);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 3), pirate);
    }

    /// <summary>
    /// Игра на карте 7x7: миссионер на маяке в месте высадки,
    /// за маяком закрытая стрелка или лёд passThroughTile, за ними бутылки с ромом -
    /// их открывает маяк, стрелку или лёд он не смотрит
    /// </summary>
    private static TestGame CreateGameWithMissionerOnLighthouseBeforeClosedPassThrough(
        TileParams passThroughTile, int bottles, out Pirate missioner)
    {
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.Lighthouse(),
            [new Position(3, 2)] = passThroughTile,
            [new Position(3, 3)] = TileParams.RumBottle(bottles),
        });
        var game = new TestGame(map, 7);
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Missioner);
        missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        // высадка на маяк и просмотры с него: бутылки и три клетки в стороне от стрелки или льда
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(3, 1), missioner);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 3), missioner);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(1, 2), missioner);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(2, 1), missioner);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(2, 2), missioner);
        return game;
    }

    /// <summary>
    /// Игра 2х2 (режим TwoPlayersInTeam) на карте mapSize с заданными клетками,
    /// остальные клетки земли пустые; команды 0 и 2 - союзники, ходит команда 0
    /// </summary>
    private static Game CreateTwoPlayersInTeamGame(int mapSize, Dictionary<Position, TileParams> tiles)
    {
        IPlayer[] players =
        [
            new HumanPlayer(1, "HumanPlayer1"),
            new HumanPlayer(2, "HumanPlayer2"),
            new HumanPlayer(3, "HumanPlayer3"),
            new HumanPlayer(4, "HumanPlayer4"),
        ];
        var map = new FixedMapGenerator(tiles);
        return new Game(new GameRequest(mapSize, map, players, GameModeType.TwoPlayersInTeam, 1));
    }

    /// <summary>
    /// Сделать ход текущей команды с клетки from на клетку to -
    /// пиратом pirate, если он задан, иначе первым доступным пиратом
    /// </summary>
    private static void SetMoveAndTurn(Game game, TilePosition from, TilePosition to, Pirate? pirate = null)
    {
        var moves = game.GetAvailableMoves();
        var moveNum = moves.IndexOf(moves.Single(m => m.From == from && m.To == to));
        if (game.CurrentPlayer is IHumanPlayer humanPlayer)
            humanPlayer.SetMove(moveNum, pirate?.Id);

        game.Turn();
    }

    /// <summary>
    /// Игра, где обычный пират высадился на клетку landingTile в месте высадки
    /// и там же стоит миссионер в обычном состоянии,
    /// центральная линия карты состоит из клеток secondLineTile
    /// </summary>
    private static TestGame CreateGameWithUsualAndMissionerOnLanding(
        TileParams landingTile, TileParams secondLineTile, out Pirate usual, out Pirate missioner)
    {
        var game = new TestGame(new ThreeTileMapGenerator(landingTile, secondLineTile, TileParams.Empty()));

        // высадка с корабля открывает клетку в месте высадки
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);

        usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        return game;
    }

    /// <summary>
    /// Проверить ходы с монетой (обычной и большой) с клетки, где стоят обычный пират и миссионер:
    /// ход с монетой на клетку coinTarget предлагается обычному пирату и не предлагается миссионеру,
    /// а тот же ход без монеты доступен обоим
    /// </summary>
    private static void AssertCoinMovesNotForMissioner(TestGame game, Pirate usual, Pirate missioner, Position coinTarget)
    {
        var moves = game.GetAvailableMoves();

        // Act
        var coinMove = Assert.Single(moves, m => m.From == usual.Position && m.To.Position == coinTarget &&
                                                (m.WithCoin || m.WithBigCoin));

        // Assert - исполнитель хода с монетой только обычный пират
        Assert.Contains(usual, game.Board.GetMoveActors(0, coinMove));
        Assert.DoesNotContain(missioner, game.Board.GetMoveActors(0, coinMove));
        Assert.False(game.Board.CanMakeMove(missioner, coinMove));

        // тот же путь без монеты доступен обоим
        var plainMove = Assert.Single(moves, m => m.From == usual.Position && m.To.Position == coinTarget &&
                                                 !m.WithCoin && !m.WithBigCoin);
        Assert.Contains(usual, game.Board.GetMoveActors(0, plainMove));
        Assert.Contains(missioner, game.Board.GetMoveActors(0, plainMove));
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

    /// <summary>
    /// Генератор карты с заданными клетками, остальные клетки земли пустые
    /// </summary>
    private class FixedMapGenerator(Dictionary<Position, TileParams> tiles) : IMapGenerator
    {
        public int MapId => 1;

        public string TilesPackName => "unit-test";

        public int TotalCoins => 1;

        public Tile GetNext(Position position)
        {
            var tileParams = tiles.TryGetValue(position, out var knownTile) ? knownTile.Clone() : TileParams.Empty();
            tileParams.Position = position;

            var tile = new Tile(tileParams);
            tile.Levels[0].Coins = tile.CoinsCount();
            tile.Levels[0].BigCoins = tile.BigCoinsCount();

            return tile;
        }

        public void Swap(Position from, Position to)
        {
            var fromTile = tiles.GetValueOrDefault(from);
            var toTile = tiles.GetValueOrDefault(to);

            if (toTile != null)
                tiles[from] = toTile;
            else
                tiles.Remove(from);

            if (fromTile != null)
                tiles[to] = fromTile;
            else
                tiles.Remove(to);
        }

        public bool HasUnassignedTiles => false;

        public Tile TakeNextUnassignedTile(Position position) =>
            throw new NotSupportedException("No unassigned tiles");
    }

    private static void AssertPack(ITilesPack pack, int totalTiles, int emptyTiles, int missionerTiles = 1, int fridayTiles = 1)
    {
        Assert.Equal(totalTiles, pack.AllTiles.Length);
        Assert.Equal(fridayTiles, pack.AllTiles.Count(t => t.Type == TileType.Friday));
        Assert.Equal(missionerTiles, pack.AllTiles.Count(t => t.Type == TileType.Missioner));
        Assert.Equal(emptyTiles, pack.AllTiles.Count(t => t.Type == TileType.Empty));
    }
}

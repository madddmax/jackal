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

public class FridayTests
{
    [Fact]
    public void OneFriday_GetAvailableMoves_ReturnNearestMoves()
    {
        // Arrange - Пятница в месте высадки, остальные клетки пустые
        var fridayMap = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.Empty(), TileParams.Empty());
        var game = new TestGame(fridayMap);

        // Act - высадка с корабля на Пятницу
        game.Turn();
        var moves = game.GetAvailableMoves();

        // Assert - доступно 4 хода на соседние клетки с Пятницей в месте высадки
        Assert.Equal(4, moves.Count);
        Assert.Equal(new TilePosition(2, 1), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 0), // свой корабль
                new(2, 2),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void OneFriday_Turn_ReturnNewPirate()
    {
        // Arrange - Пятница в месте высадки, остальные клетки пустые
        var fridayMap = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.Empty(), TileParams.Empty());
        var game = new TestGame(fridayMap);

        // Act - высадка с корабля на Пятницу
        game.Turn();

        // Assert - пиратов стало больше: 1 обычный и 1 Пятница в месте высадки
        Assert.Equal(2, game.Board.AllPirates.Count);
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);
        Assert.Equal(PirateType.Usual, game.Board.AllPirates.Single(p => p != friday).Type);
        Assert.Equal(new TilePosition(2, 1), friday.Position);
        Assert.Equal(0, friday.TeamId);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void OneFridayThenShipThenSameFridayAgain_Turn_ReturnOneNewPirate()
    {
        // Arrange - Пятница в месте высадки, остальные клетки пустые
        var fridayMap = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.Empty(), TileParams.Empty());
        var game = new TestGame(fridayMap);

        // Act - высадка с корабля на Пятницу
        game.Turn();

        // обратно на корабль
        game.SetMoveAndTurn(2, 0);

        // высадка с корабля на уже открытую Пятницу
        game.Turn();

        // Assert - пиратов не прибавилось: 1 обычный и 1 Пятница
        Assert.Equal(2, game.Board.AllPirates.Count);
        Assert.Single(game.Board.AllPirates.Where(p => p.Type == PirateType.Usual));
        Assert.Single(game.Board.AllPirates.Where(p => p.Type == PirateType.Friday));
        Assert.Equal(3, game.TurnNumber);
    }

    [Fact]
    public void LighthouseThenSearchFriday_Turn_ReturnNoNewPirate()
    {
        // Arrange - маяк в месте высадки и единственная Пятница рядом
        var lighthouseFridayMap = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 1)] = TileParams.Lighthouse(),
            [new Position(2, 2)] = TileParams.Friday(),
        });
        var game = new TestGame(lighthouseFridayMap);

        // Act - высадка с корабля на маяк
        game.Turn();

        // по очереди смотрим неизвестные клетки: все Пятницы
        game.Turn();
        game.Turn();
        game.Turn();
        game.Turn();

        // Assert - пиратов не прибавилось: 1 обычный, Пятница остался на клетке
        Assert.Single(game.Board.AllPirates);
        Assert.Equal(TileType.Friday, game.Board.Map[2, 2].Type);
        Assert.False(game.Board.Map[2, 2].Used);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void FridayAndUsualOnOneTile_EnemyNearby_AttackMoveWithFridayId_UsualPirateAttacks()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Empty(), TileParams.Empty()));

        // высадка с корабля, добавляем Пятницу в место высадки
        game.Turn();
        var usual = game.Board.Teams[0].Pirates.Single();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // добавляем пирата противника на соседнюю клетку
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        var enemy = game.Board.Teams[1].Pirates.Single();

        var moves = game.GetAvailableMoves();
        var attackMove = moves.Single(m => m.To == new TilePosition(2, 2));

        // Assert - Пятница не может атаковать, обычный пират может
        Assert.False(game.Board.CanMakeMove(friday, attackMove));
        Assert.True(game.Board.CanMakeMove(usual, attackMove));

        // Act - ход-атака с ИД Пятницы
        game.Turn(moves.IndexOf(attackMove), friday.Id);

        // Assert - атакует обычный пират, Пятница остаётся на месте
        Assert.Equal(new TilePosition(2, 2), usual.Position);
        Assert.Equal(game.Board.Teams[1].ShipPosition, enemy.Position.Position);
        Assert.Equal(new TilePosition(2, 1), friday.Position);
        Assert.Null(game.Board.DeadPirates);
    }

    [Fact]
    public void FridayNearEnemy_GetAvailableMoves_ReturnNoMoveToEnemy()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.Empty(), out _);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));

        // Act
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - доступно 3 хода: на две закрытые клетки и на корабль, к врагу хода нет
        Assert.Equal(3, fridayMoves.Count);
        Assert.DoesNotContain(fridayMoves, m => m.To.Position == new Position(2, 2));
    }

    [Fact]
    public void FridayOpensArrowToEnemy_Turn_FridayDies()
    {
        // Arrange
        var map = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.OneArrowUp(), TileParams.Empty());
        var game = new TestGame(map);

        // высадка с корабля на Пятницу
        game.Turn();
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);

        // добавляем пирата противника туда, куда ведёт закрытая стрелка
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3));
        var enemy = game.Board.Teams[1].Pirates.Single();

        // Act - Пятница открывает стрелку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница случайно "атаковал" и погиб, враг на месте
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
        Assert.Equal(new TilePosition(2, 3), enemy.Position);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OpenArrowToEnemy_GetAvailableMoves_ReturnNoMoveForFriday()
    {
        // Arrange
        var map = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.OneArrowUp(), TileParams.Empty());
        var game = new TestGame(map);

        // высадка с корабля на Пятницу
        game.Turn();
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);
        var usual = game.Board.AllPirates.Single(p => p.Type == PirateType.Usual);

        // обычный пират открывает стрелку и проходит по ней
        game.SetMoveAndTurn(2, 2);
        game.Turn();

        // убираем обычного пирата и ставим врага в конце стрелки
        game.KillPirate(usual);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 3));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - по открытой стрелке к врагу Пятница попасть не может
        Assert.Single(game.Board.Teams[0].Pirates);
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(2, 3));
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(2, 2));
    }

    [Fact]
    public void FridayNearCannonWithEnemyOnLanding_GetAvailableMoves_ReturnNoCannonMove()
    {
        // Arrange - Пятница в месте высадки, рядом открытая пушка,
        // она выстреливает в воду правее острова
        var game = CreateGameWithFriday(TileParams.Cannon(DirectionType.Right), out var friday);
        game.Board.OpenTile(new Position(2, 2));

        // Assert - пока вода в месте приводнения свободна, Пятница может зайти на пушку
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == friday.Position)
            .ToList();
        Assert.Contains(fridayMoves, m => m.To.Position == new Position(2, 2));

        // Act - в воде в месте приводнения плывёт соперник
        game.AddEnemyTeamAndPirate(new TilePosition(4, 2));

        fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == friday.Position)
            .ToList();

        // Assert - Пятнице доступны две закрытые клетки и корабль,
        // а ход на пушку, которая выстрелит его к сопернику, не предлагается
        Assert.Equal(3, fridayMoves.Count);
        Assert.DoesNotContain(fridayMoves, m => m.To.Position == new Position(2, 2));
    }

    [Fact]
    public void UsualAndFridayOnOneTile_CannonShootsEnemyInWater_CannonMoveWithFridayId_UsualPirateAttacks()
    {
        // Arrange - обычный пират и Пятница в месте высадки, рядом открытая пушка,
        // в воде в месте приводнения плывёт соперник
        var game = CreateGameWithFriday(TileParams.Cannon(DirectionType.Right), out var friday);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Usual);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual && p.Position == friday.Position);
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(4, 2));
        var enemy = game.Board.Teams[1].Pirates.Single();

        var moves = game.GetAvailableMoves();
        var cannonMove = moves.Single(m => m.To == new TilePosition(2, 2));

        // Assert - Пятница не может атаковать, обычный пират может
        Assert.Equal(new TilePosition(2, 1), cannonMove.From);
        Assert.False(game.Board.CanMakeMove(friday, cannonMove));
        Assert.True(game.Board.CanMakeMove(usual, cannonMove));
        Assert.Equal([usual], game.Board.GetMoveActors(0, cannonMove));

        // Act - выстрел пушкой с ИД Пятницы
        game.Turn(moves.IndexOf(cannonMove), friday.Id);

        // Assert - стреляет обычный пират, Пятница остаётся на месте
        Assert.Equal([enemy], game.Board.DeadPirates);
        Assert.Equal(new TilePosition(4, 2), usual.Position);
        Assert.Equal(new TilePosition(2, 1), friday.Position);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void EnemyFridayAttacked_Turn_FridayJoinsAttackerTeam()
    {
        // Arrange
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()));
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var friday = game.Board.Teams[1].Pirates.Single();
        var fridayId = friday.Id;

        // Act - высадка с корабля и атака на Пятницу
        game.Turn();
        game.SetMoveAndTurn(2, 2);

        // Assert - Пятница перешёл в нашу команду, не погиб и остался на той же клетке
        Assert.Equal(0, friday.TeamId);
        Assert.Equal(fridayId, friday.Id);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
        Assert.Empty(game.Board.Teams[1].Pirates);
        Assert.Null(game.Board.DeadPirates);

        // Пятницей теперь ходит наша команда
        Assert.Contains(game.GetAvailableMoves(), m => m.From == new TilePosition(2, 2));
    }

    [Fact]
    public void EnemyFridayOnCannibalAttacked_Turn_AttackerDiesFridayStaysWithEnemy()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Cannibal(), TileParams.Empty()));
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var friday = game.Board.Teams[1].Pirates.Single();

        // Act - высадка с корабля и атака на Пятницу у людоеда
        game.Turn();
        game.SetMoveAndTurn(2, 2);

        // Assert - людоед съел нападающего, Пятница остался у противника
        Assert.Equal(PirateType.Usual, game.Board.DeadPirates.Single().Type);
        Assert.Equal(1, friday.TeamId);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.Contains(friday, game.Board.Teams[1].Pirates);
    }

    [Fact]
    public void ShipMovesOverSwimmingFriday_Turn_FridayDies()
    {
        // Arrange
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7);

        // Пятница противника плывёт рядом с нашим кораблём
        game.AddEnemyTeamAndPirate(new TilePosition(2, 0), type: PirateType.Friday);
        var friday = game.Board.Teams[1].Pirates.Single();

        // Act - сдвигаем корабль на пловца
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(2, 0));

        // Assert - Пятница погиб, а не перешёл на нашу сторону
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(1, friday.TeamId);
        Assert.Empty(game.Board.Teams[1].Pirates);
        Assert.Equal(new Position(2, 0), game.Board.Teams[0].ShipPosition);
    }

    [Fact]
    public void FridayComesToCannibal_Turn_FridayAlive()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.Cannibal(), out var friday);

        // Act - Пятница открывает людоеда
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница жив и стоит у людоеда
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.Equal(2, game.Board.AllPirates.Count);
        Assert.Contains(game.GetAvailableMoves(), m => m.From == new TilePosition(2, 2));
    }

    [Fact]
    public void UsualPirateComesToCannibal_Turn_PirateDies()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Cannibal(), TileParams.Empty()));

        // Act - высадка с корабля и заход на людоеда
        game.Turn();
        game.SetMoveAndTurn(2, 2);

        // Assert
        Assert.Equal(PirateType.Usual, game.Board.DeadPirates.Single().Type);
        Assert.Empty(game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void FridayBringsCoinToCannibal_Turn_CoinStaysOnCannibal()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.Cannibal(), out var friday);
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(new TilePosition(2, 1));

        // Act - Пятница несёт монету на людоеда
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday, withCoin: true);

        // Assert - монета осталась лежать на людоеде
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 1)].Coins);
        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].Coins);
    }

    [Fact]
    public void UsualPirateBringsCoinToCannibal_Turn_CoinStaysOnCannibal()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Cannibal(), TileParams.Empty()));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(new TilePosition(2, 1));

        // Act - пират несёт монету на людоеда
        game.SetMoveAndTurn(2, 2, withCoin: true);

        // Assert - пират погиб, монета осталась лежать на людоеде
        Assert.Equal(PirateType.Usual, game.Board.DeadPirates.Single().Type);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 1)].Coins);
        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].Coins);
    }

    [Fact]
    public void UsualPirateBringsBigCoinToCannibal_Turn_BigCoinStaysOnCannibal()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(TileParams.BigCoin(), TileParams.Cannibal(), TileParams.Empty()));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));

        // Act - пират несёт большую монету на людоеда
        game.SetMoveAndTurn(2, 2, withBigCoin: true);

        // Assert - пират погиб, большая монета осталась лежать на людоеде
        Assert.Equal(PirateType.Usual, game.Board.DeadPirates.Single().Type);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 1)].BigCoins);
        Assert.Equal(1, game.Board.Map[new TilePosition(2, 2)].BigCoins);
    }

    [Fact]
    public void FridayComesToTrap_Turn_FridayNotTrapped()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.Trap(), out var friday);

        // Act - Пятница открывает ловушку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница не застрял, доступны обычные ходы без бутылки с ромом
        Assert.False(friday.IsInTrap);
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 2))
            .ToList();
        Assert.Equal(4, fridayMoves.Count);
        Assert.All(fridayMoves, m => Assert.False(m.WithRumBottle));
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void UsualPirateInTrap_FridayComes_Turn_BothPiratesAreFree()
    {
        // Arrange
        var game = new TestGame(new ThreeTileMapGenerator(TileParams.Empty(), TileParams.Trap(), TileParams.Empty()));

        // высадка с корабля и заход в ловушку
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        var usual = game.Board.Teams[0].Pirates.Single();
        Assert.True(usual.IsInTrap);

        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Act - Пятница приходит в ловушку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - оба свободны
        Assert.False(usual.IsInTrap);
        Assert.False(friday.IsInTrap);
    }

    [Fact]
    public void FridayOnSpinning_GetAvailableMoves_ReturnFreeExitMoves()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.SpinningMount(), out var friday);
        game.Board.Teams[0].RumBottles = 1;

        // Пятница заходит на гору
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        Assert.Equal(new TilePosition(2, 2, 4), friday.Position);

        // Act
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 2, 4))
            .ToList();

        // Assert - сразу доступны 4 выхода на соседние клетки и спуск на уровень ниже,
        // бутылка с ромом не нужна
        Assert.Equal(5, fridayMoves.Count);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 1),
                new(2, 3),
                new(3, 2),
                new(2, 2, 3) // следующий уровень горы
            },
            fridayMoves.Select(m => m.To)
        );
        Assert.All(fridayMoves, m => Assert.False(m.WithRumBottle));
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void FridayExitsSpinning_Turn_FridayLeavesSpinning()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.SpinningMount(), out var friday);

        // Пятница заходит на гору
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Act - следующим ходом сразу уходит с горы
        game.SetMoveAndTurn(new TilePosition(2, 2, 4), new TilePosition(2, 3), friday);

        // Assert
        Assert.Equal(new TilePosition(2, 3), friday.Position);
        Assert.Equal(4, game.TurnNumber);
    }

    [Fact]
    public void UsualPirateOnSpinningWithFriday_ExitMoveWithUsualId_FridayLeavesSpinning()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.SpinningMount(), out var friday);
        game.Board.Teams[0].RumBottles = 1;

        // Пятница заходит на гору, добавляем обычного пирата на тот же уровень
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        game.AddOwnTeamPirate(new TilePosition(2, 2, 4), PirateType.Usual);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual && p.Position.Level > 0);

        var moves = game.GetAvailableMoves();
        var freeExit = moves.Single(m => m.From == new TilePosition(2, 2, 4) &&
                                         m.To == new TilePosition(2, 3) &&
                                         !m.WithRumBottle);
        var rumExit = moves.Single(m => m.From == new TilePosition(2, 2, 4) &&
                                        m.To == new TilePosition(2, 3) &&
                                        m.WithRumBottle);

        // Assert - свободный выход доступен только Пятнице, выход за бутылку только обычному пирату
        Assert.True(game.Board.CanMakeMove(friday, freeExit));
        Assert.False(game.Board.CanMakeMove(usual, freeExit));
        Assert.True(game.Board.CanMakeMove(usual, rumExit));
        Assert.False(game.Board.CanMakeMove(friday, rumExit));

        // Act - свободный выход с ИД обычного пирата
        game.SetMoveAndTurn(new TilePosition(2, 2, 4), new TilePosition(2, 3), usual);

        // Assert - ушёл Пятница, бутылка не потрачена
        Assert.Equal(new TilePosition(2, 3), friday.Position);
        Assert.Equal(new TilePosition(2, 2, 4), usual.Position);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void FridayOnSpinningStepDown_Turn_FridayGoesToNextLevel()
    {
        // Arrange - Пятница на горе, у команды есть бутылка с ромом
        var game = CreateGameWithFriday(TileParams.SpinningMount(), out var friday);
        game.Board.Teams[0].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        Assert.Equal(new TilePosition(2, 2, 4), friday.Position);

        // Act - Пятница спускается на следующий уровень
        game.SetMoveAndTurn(new TilePosition(2, 2, 4), new TilePosition(2, 2, 3), friday);

        // Assert - бутылка не потрачена
        Assert.Equal(new TilePosition(2, 2, 3), friday.Position);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);

        // Act - следующим ходом уходит с горы на соседнюю клетку
        game.SetMoveAndTurn(new TilePosition(2, 2, 3), new TilePosition(2, 3), friday);

        // Assert
        Assert.Equal(new TilePosition(2, 3), friday.Position);
    }

    [Fact]
    public void FridayOnSpinningWithCoin_GetAvailableMoves_ReturnStepDownAndExitMovesWithAndWithoutCoin()
    {
        // Arrange - Пятница на горе, соседние клетки открыты, монета лежит на его уровне
        var game = CreateGameWithFriday(TileParams.SpinningMount(), out var friday);
        game.Board.Teams[0].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.Board.OpenTile(new Position(3, 2));
        game.AddCoin(new TilePosition(2, 2, 4));

        // Act
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 2, 4))
            .ToList();

        // Assert - на каждую из пяти целей (четыре соседние клетки и следующий уровень)
        // есть ход с монетой и без монеты, ходов за бутылку у Пятницы нет
        var targets = new List<TilePosition>
        {
            new(1, 2, 4), // соседняя гора
            new(2, 1),
            new(2, 3),
            new(3, 2, 4), // соседняя гора
            new(2, 2, 3)
        };
        Assert.Equal(10, fridayMoves.Count);
        Assert.All(targets, target =>
        {
            Assert.Single(fridayMoves, m => m.To == target && m.WithCoin);
            Assert.Single(fridayMoves, m => m.To == target && !m.WithCoin && !m.WithBigCoin);
        });
        Assert.All(fridayMoves, m => Assert.False(m.WithRumBottle));
    }

    [Fact]
    public void FridayOnSpinningNearCrocodile_GetAvailableMoves_ReturnStepDownAndReturnMoves()
    {
        // Arrange - Пятница на горе, рядом открытый крокодил
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.SpinningMount(),
            [new Position(2, 3)] = TileParams.Crocodile(),
        });
        var game = new TestGame(map);

        // высадка с корабля, возвращаем пирата на корабль, добавляем Пятницу
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Пятница заходит на гору
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        game.Board.OpenTile(new Position(2, 3));

        // Act - ходы, начинающиеся и заканчивающиеся на одной клетке горы
        var moves = game.GetAvailableMoves();
        var movesOnSpinning = moves
            .Where(m => m.From == friday.Position && m.To.Position == friday.Position.Position)
            .ToList();

        // Assert - это два разных хода: спуск на следующий уровень
        // и выход на крокодила с возвратом на верхний уровень
        var stepDown = Assert.Single(movesOnSpinning, m => m.To.Level == 3);
        var crocodileReturn = Assert.Single(movesOnSpinning, m => m.To.Level == 4);
        Assert.Equal(new TilePosition(2, 2, 4), stepDown.From);
        Assert.Equal(new TilePosition(2, 2, 4), crocodileReturn.From);
        Assert.All(movesOnSpinning, m => Assert.False(m.WithRumBottle));

        // Act - выход на крокодила с возвратом
        game.Turn(moves.IndexOf(crocodileReturn), friday.Id);

        // Assert - Пятница остался на верхнем уровне, бутылка не потрачена
        Assert.Equal(new TilePosition(2, 2, 4), friday.Position);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);

        // Act - следующим ходом спускается на следующий уровень
        game.SetMoveAndTurn(new TilePosition(2, 2, 4), new TilePosition(2, 2, 3), friday);

        // Assert
        Assert.Equal(new TilePosition(2, 2, 3), friday.Position);
    }

    [Fact]
    public void FridayOpensAirplane_Turn_GivesFlightsAndStay()
    {
        // Arrange - Пятница в месте высадки, впереди клетка самолета
        var map = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.Airplane(), TileParams.Empty());
        var game = new TestGame(map);

        // высадка с корабля на Пятницу
        game.Turn();
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);

        // Act - Пятница заходит на закрытый самолет
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - в тот же ход доступны перелеты на все клетки острова и отказ от полета,
        // прямого перелета на корабль нет
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.Equal(1, game.TurnNumber);

        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 2))
            .ToList();

        Assert.Equal(5, fridayMoves.Count);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 1),
                new(2, 2), // остаться на клетке самолета
                new(2, 3),
                new(3, 2)
            },
            fridayMoves.Select(m => m.To)
        );
        Assert.True(Assert.Single(fridayMoves, m => m.To == new TilePosition(2, 2)).WithAirplaneStay);
        Assert.DoesNotContain(fridayMoves, m => m.To == new TilePosition(2, 0));
    }

    [Fact]
    public void FridayStaysOnAirplaneThenFlies_Turn_AirplaneUsedOnlyByFlight()
    {
        // Arrange - Пятница в месте высадки, впереди клетка самолета
        var map = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.Airplane(), TileParams.Empty());
        var game = new TestGame(map);

        game.Turn();
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Act - Пятница остается на самолете, отказываясь от полета
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(2, 2), friday);

        // Assert - самолет остаётся неиспользованным
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.False(game.Board.Map[2, 2].Used);
        Assert.Equal(2, game.TurnNumber);

        // Act - следующим ходом Пятница улетает
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(2, 3), friday);

        // Assert - самолет использован
        Assert.Equal(new TilePosition(2, 3), friday.Position);
        Assert.True(game.Board.Map[2, 2].Used);
    }

    [Fact]
    public void UsualPirateAfterFriday_EntersAirplaneAndCanStay()
    {
        // Arrange - Пятница остался на неиспользованном самолете, обычный пират заходит на него
        var map = new ThreeTileMapGenerator(TileParams.Friday(), TileParams.Airplane(), TileParams.Empty());
        var game = new TestGame(map);

        game.Turn();
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(2, 2), friday);

        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), usual);

        // Assert - обычный пират в тот же ход может улететь или остаться
        Assert.Equal(2, game.TurnNumber);
        Assert.False(game.Board.Map[2, 2].Used);

        var moves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 2))
            .ToList();

        Assert.Equal(5, moves.Count);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 1),
                new(2, 2), // остаться на клетке самолета
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 2)).WithAirplaneStay);
    }

    [Fact]
    public void FridayOnShip_GetAvailableMoves_ReturnNoShipMovesForFriday()
    {
        // Arrange
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7, 2);
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        var usual = game.Board.Teams[0].Pirates.First(p => p.Type == PirateType.Usual);

        // Act
        var moves = game.GetAvailableMoves();
        var shipMove = moves.Single(m => m.To == new TilePosition(2, 0));
        var landingMove = moves.Single(m => m.To == new TilePosition(3, 1));

        // Assert - ходы корабля и высадка доступны, но кораблём Пятница не ходит
        Assert.Equal(3, moves.Count);
        Assert.False(game.Board.CanMakeMove(friday, shipMove));
        Assert.True(game.Board.CanMakeMove(usual, shipMove));
        Assert.True(game.Board.CanMakeMove(friday, landingMove));

        // Act - ход корабля с ИД Пятницы
        game.Turn(moves.IndexOf(shipMove), friday.Id);

        // Assert - корабль всё равно пошёл, т.к. на нём есть обычные пираты
        Assert.Equal(new Position(2, 0), game.Board.Teams[0].ShipPosition);
        Assert.Equal(new TilePosition(2, 0), friday.Position);
    }

    [Fact]
    public void FridayAloneOnShip_GetAvailableMoves_ReturnOnlyLandingMove()
    {
        // Arrange
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7);
        game.KillPirate(game.Board.Teams[0].Pirates.Single());
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Friday);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - Пятница один на корабле, корабль не двигается, доступна только высадка
        var move = Assert.Single(moves);
        Assert.Equal(new TilePosition(3, 0), move.From);
        Assert.Equal(new TilePosition(3, 1), move.To);
    }

    [Fact]
    public void FridayNearRum_GetAvailableMoves_ReturnNoMovesToRum()
    {
        // Arrange - бочка с ромом и две бутылки на центральной линии
        var game = CreateGameWithFriday(TileParams.RumBottle(2), out _);
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(3, 2));

        // Act
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert - на закрытую клетку зайти можно, на открытые бутылки рома нельзя
        Assert.Contains(fridayMoves, m => m.To.Position == new Position(1, 2));
        Assert.DoesNotContain(fridayMoves, m => m.To.Position == new Position(2, 2));
        Assert.DoesNotContain(fridayMoves, m => m.To.Position == new Position(3, 2));
    }

    [Fact]
    public void FridayNearRumBarrel_GetAvailableMoves_ReturnNoMoveToRumBarrel()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.RumBarrel(), out _);
        game.Board.OpenTile(new Position(2, 2));

        // Act
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == new TilePosition(2, 1))
            .ToList();

        // Assert
        Assert.Contains(fridayMoves, m => m.To.Position == new Position(1, 2));
        Assert.DoesNotContain(fridayMoves, m => m.To.Position == new Position(2, 2));
    }

    [Fact]
    public void FridayNearEmptyRumBottles_GetAvailableMoves_ReturnMoveToRumBottles()
    {
        // Arrange - бутылки с рома уже забрали
        var game = CreateGameWithFriday(TileParams.RumBottle(2), out var friday);
        game.Board.OpenTile(new Position(2, 2));
        game.Board.Map[2, 2].Used = true;

        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.From == new TilePosition(2, 1) && m.To.Position == new Position(2, 2));

        // Act - Пятница заходит на пустую клетку с бутылками
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
    }

    [Fact]
    public void FridayOpensTwoRumBottles_Turn_FridayDiesAndSecondBottleGoesToTeam()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.RumBottle(2), out var friday);

        // Act - Пятница открывает две бутылки с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница выпил одну бутылку и погиб, вторая ушла в запас команды, клетка использована
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(TileType.RumBottle, rumTile.Type);
        Assert.Equal(2, rumTile.Code);
        Assert.True(rumTile.Used);
    }

    [Fact]
    public void FridayOpensOneRumBottle_Turn_FridayDiesAndNoBottlesLeft()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.RumBottle(), out var friday);

        // Act - Пятница открывает бутылку с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница выпил единственную бутылку и погиб
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(1, rumTile.Code);
        Assert.True(rumTile.Used);
    }

    [Fact]
    public void FridayOpensThreeRumBottles_Turn_FridayDiesAndTwoBottlesGoToTeam()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.RumBottle(3), out var friday);

        // Act - Пятница открывает три бутылки с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница выпил одну бутылку и погиб, остальные две ушли в запас команды
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(2, game.Board.Teams[0].RumBottles);
        Assert.True(game.Board.Map[2, 2].Used);

        // Act - обычный пират заходит на использованную клетку с ромом
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));

        // Assert - бутылки второй раз не начисляются, пират жив
        var usual = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), usual.Position);
        Assert.Equal(2, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void TwoRumBottlesNextToLanding_FridayOpensRumBottles_Turn_FridayDiesAndSecondBottleGoesToTeam()
    {
        // Arrange - случайная карта 7x7 на одну команду по 3 пирата:
        // в месте высадки Пятница, рядом клетка рома с двумя бутылками
        const int mapSize = 7;
        var map = new TestMapGenerator(2122946606, mapSize)
            .SetTile(new Position(3, 1), TileParams.Friday())
            .SetTile(new Position(2, 1), TileParams.RumBottle(2));
        var game = new TestGame(map, mapSize, piratesPerPlayer: 3);

        // Act - высадка с корабля открывает Пятницу, Пятница идёт на бутылки с ромом
        game.SetMoveAndTurn(3, 1);
        var friday = game.Board.AllPirates.Single(p => p.Type == PirateType.Friday);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(2, 1), friday);

        // Assert - Пятница выпил одну бутылку и погиб,
        // вторая ушла в запас команды, клетка использована
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        var rumTile = game.Board.Map[2, 1];
        Assert.Equal(TileType.RumBottle, rumTile.Type);
        Assert.Equal(2, rumTile.Code);
        Assert.True(rumTile.Used);

        // Act - обычный пират заходит на использованную клетку
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(2, 1));

        // Assert - бутылка второй раз не начисляется
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.True(rumTile.Used);
    }

    [Fact]
    public void FridayOpensRumBarrel_Turn_FridayDies()
    {
        // Arrange
        var game = CreateGameWithFriday(TileParams.RumBarrel(), out var friday);

        // Act - Пятница открывает бочку с ромом
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
    }

    [Fact]
    public void FridayOpensArrowToOpenRumBarrel_Turn_FridayDies()
    {
        // Arrange - за закрытой стрелкой уже открытая бочка с ромом
        var game = CreateGameWithFriday(TileParams.OneArrowUp(), out var friday, TileParams.RumBarrel());
        game.Board.OpenTile(new Position(2, 3));

        // Act - Пятница открывает стрелку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница не ходит за ромом и не может остановиться на стрелке - погиб
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
        Assert.Equal(3, game.TurnNumber);
    }

    [Fact]
    public void FridaySearchesRumBottlesByLighthouse_Turn_FridayStaysAliveAndBottlesStayOnTile()
    {
        // Arrange - Пятница на маяке, рядом две бутылки с ромом
        var game = CreateGameWithFridayOnLighthouse(TileParams.RumBottle(2), TileParams.Empty(), out var friday);

        // Act - Пятница смотрит маяком бутылки и остальные клетки
        ViewAllTilesByLighthouse(game, friday);

        // Assert - бутылки открыты, но остались на клетке, Пятница жив
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(TileType.RumBottle, rumTile.Type);
        Assert.Equal(2, rumTile.Code);
        Assert.False(rumTile.Used);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 1), friday.Position);
        Assert.Equal(1, game.TurnNumber);
    }

    [Fact]
    public void FridayNearBottlesOpenedByLighthouse_GetAvailableMoves_ReturnNoMoveToBottles()
    {
        // Arrange - бутылки с ромом открыты маяком, Пятница стоит на маяке рядом
        var game = CreateGameWithFridayOnLighthouse(TileParams.RumBottle(2), TileParams.Empty(), out var friday);
        ViewAllTilesByLighthouse(game, friday);

        // Act
        var fridayMoves = game.GetAvailableMoves()
            .Where(m => m.From == friday.Position)
            .ToList();

        // Assert - на бутылки хода нет, на соседние пустые клетки есть
        Assert.DoesNotContain(fridayMoves, m => m.To.Position == new Position(2, 2));
        Assert.Contains(fridayMoves, m => m.To.Position == new Position(1, 2));
        Assert.Contains(fridayMoves, m => m.To.Position == new Position(3, 2));
    }

    [Fact]
    public void FridayOnAirplaneOpenedByLighthouse_GetAvailableMoves_ReturnNoFlightToBottles()
    {
        // Arrange - маяком открыты бутылки с ромом слева от места высадки и самолёт в центре карты
        var game = CreateGameWithFridayOnLighthouse(TileParams.Airplane(), TileParams.RumBottle(2), out var friday);
        ViewAllTilesByLighthouse(game, friday);

        // Act - Пятница заходит на неиспользованный самолёт
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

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
    public void FridayOpensPassThroughToBottlesOpenedByLighthouse_Turn_FridayDiesAndRemainingBottlesGoToTeam(
        bool passThroughIsIce, int bottles)
    {
        // Arrange - Пятница на маяке, за маяком закрытая стрелка или лёд,
        // их единственное продолжение - бутылки с ромом, открытые маяком, их ещё никто не брал
        TileParams passThroughTile = passThroughIsIce ? TileParams.Ice() : TileParams.OneArrowUp();
        var game = CreateGameWithFridayOnLighthouseBeforeClosedPassThrough(passThroughTile, bottles, out var friday);

        // Act - Пятница открывает стрелку или лёд
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 2), friday);

        // Assert - Пятница не ходит за ромом и не может остановиться на стрелке или льду:
        // его заносит на бутылки, одну бутылку он выпивает и погибает,
        // остальные уходят в запас команды, бутылок на клетке не остаётся;
        // гибель заканчивает ход команды сразу, без дополнительных ходов
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
        Assert.Equal(bottles - 1, game.Board.Teams[0].RumBottles);
        Assert.True(game.Board.Map[3, 3].Used);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void FridayOpensRumBottlesInTwoPlayersInTeamMode_Turn_BottlesGoToBothAlliedTeams()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники, рядом с местом высадки две бутылки с ромом
        var game = CreateTwoPlayersInTeamGame(5, new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.RumBottle(2),
        });

        // команда 0 высаживается на берег, Пятница присоединяется к её пирату
        SetMoveAndTurn(game, new TilePosition(2, 0), new TilePosition(2, 1));
        game.AddPirate(0, new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Act - доходим до хода команды 0, Пятница открывает бутылки с ромом
        for (var i = 0; i < 3; i++)
        {
            if (game.CurrentPlayer is IHumanPlayer humanPlayer)
                humanPlayer.SetMove(0, null);
            game.Turn();
        }
        Assert.Equal(0, game.CurrentTeamId);
        SetMoveAndTurn(game, new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - Пятница выпил одну бутылку и погиб, вторая ушла в запас обеих команд альянса
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Equal(1, game.Board.Teams[2].RumBottles);
        Assert.Equal(0, game.Board.Teams[1].RumBottles);
        Assert.Equal(0, game.Board.Teams[3].RumBottles);
        Assert.True(game.Board.Map[2, 2].Used);
    }

    [Fact]
    public void FridayOpensArrowToBottlesOpenedByLighthouseInTwoPlayersInTeamMode_Turn_BottlesGoToBothAlliedTeams()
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
        // Пятница присоединяется к её пирату
        SetMoveAndTurn(game, new TilePosition(3, 0), new TilePosition(3, 1));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(3, 3));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(1, 2));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(2, 1));
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(2, 2));
        game.AddPirate(0, new TilePosition(3, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Act - доходим до хода команды 0, Пятница открывает стрелку
        for (var i = 0; i < 3; i++)
        {
            if (game.CurrentPlayer is IHumanPlayer humanPlayer)
                humanPlayer.SetMove(0, null);
            game.Turn();
        }
        Assert.Equal(0, game.CurrentTeamId);
        SetMoveAndTurn(game, new TilePosition(3, 1), new TilePosition(3, 2), friday);

        // Assert - Пятница погиб на бутылках: одну бутылку он выпил,
        // вторая ушла в запас обеих команд альянса
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Equal(PirateType.Friday, game.Board.DeadPirates.Single().Type);
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Equal(1, game.Board.Teams[2].RumBottles);
        Assert.True(game.Board.Map[3, 3].Used);
    }

    [Fact]
    public void FridayOpensArrowWithRumAmongExits_Turn_RumExitNotOffered()
    {
        // Arrange - Пятница открывает стрелку: три её выхода ведут на закрытые клетки и назад,
        // четвёртый - на уже открытую клетку с двумя бутылками с ромом
        var game = CreateGameWithFriday(TileParams.FourArrowsPerpendicular(), out var friday, TileParams.RumBottle(2));
        game.Board.OpenTile(new Position(2, 3));

        // Act - Пятница открывает стрелку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - выход на ром не предлагается, остальные выходы доступны
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        var moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.From == friday.Position && m.To.Position == new Position(2, 3));
        Assert.Contains(moves, m => m.From == friday.Position && m.To.Position == new Position(1, 2));
        Assert.Contains(moves, m => m.From == friday.Position && m.To.Position == new Position(2, 1));
        Assert.Contains(moves, m => m.From == friday.Position && m.To.Position == new Position(3, 2));

        // Act - Пятница уходит другим выходом
        game.SetMoveAndTurn(friday.Position, new TilePosition(2, 1));

        // Assert - Пятница жив, бутылки остались на клетке
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(new TilePosition(2, 1), friday.Position);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.False(game.Board.Map[2, 3].Used);
    }

    [Fact]
    public void FridayOpensQuake_DoubleTurn_FridayPlaysQuake()
    {
        // Arrange - разлом, рядом открытая бочка с ромом
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Quake(),
            [new Position(1, 2)] = TileParams.RumBarrel(),
        });
        var game = new TestGame(map);

        // высадка с корабля, возвращаем пирата на корабль, добавляем Пятницу
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.OpenTile(new Position(1, 2));

        // Act - Пятница открывает разлом и меняет местами бочку с ромом и закрытую клетку
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(1, 2), friday);
        game.SetMoveAndTurn(new TilePosition(2, 2), new TilePosition(3, 2), friday);

        // Assert - Пятница жив, клетки поменялись местами
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(TileType.Unknown, game.Board.Map[1, 2].Type);
        Assert.Equal(TileType.RumBarrel, game.Board.Map[3, 2].Type);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.Equal(3, game.TurnNumber);
    }

    [Fact]
    public void FridayOnShipNearArrowToWater_CanDiveButNotMoveShip()
    {
        // Arrange - стрелка у корабля, два выхода которой попадают в воду рядом с кораблём
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.FourArrowsDiagonal(),
        });
        var game = new TestGame(map, 7);
        game.Board.OpenTile(new Position(3, 1));

        // Пятница один на корабле
        game.KillPirate(game.Board.Teams[0].Pirates.Single());
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Friday);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - доступны нырки в воду рядом с кораблём по стрелкам
        // и высадка на берег по диагональным стрелкам, сам корабль Пятница не двигает
        Assert.Equal(4, moves.Count);
        Assert.Equivalent(
            new List<Position> { new(4, 2), new(2, 2), new(2, 0), new(4, 0) },
            moves.Select(m => m.To.Position)
        );
        Assert.All(moves, m => Assert.False(m.IsShipMoving));
    }

    [Fact]
    public void ShipNextToArrowIntoWater_GetAvailableMoves_ReturnShipMoveAndDiveMove()
    {
        // Arrange - стрелка в месте высадки, два выхода которой попадают в воду рядом с кораблём;
        // на корабле обычный пират и Пятница
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.FourArrowsDiagonal(),
        });
        var game = new TestGame(map, 7);
        game.Board.OpenTile(new Position(3, 1));

        var usual = game.Board.Teams[0].Pirates.Single();
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // Act
        var moves = game.GetAvailableMoves()
            .Where(m => m.To.Position == new Position(2, 0))
            .ToList();

        // Assert - на одну клетку воды есть два разных хода: сдвиг корабля и нырок по стрелке
        var shipMove = moves.Single(m => m.IsShipMoving);
        var diveMove = moves.Single(m => !m.IsShipMoving);
        Assert.Null(diveMove.Prev);
        Assert.True(game.Board.CanMakeMove(usual, shipMove));
        Assert.False(game.Board.CanMakeMove(friday, shipMove));
        Assert.True(game.Board.CanMakeMove(usual, diveMove));
        Assert.True(game.Board.CanMakeMove(friday, diveMove));
    }

    [Fact]
    public void ShipNextToArrowIntoWater_Dive_Turn_PirateInWaterAndShipStays()
    {
        // Arrange - стрелка в месте высадки, выход которой попадает в воду рядом с кораблём
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.FourArrowsDiagonal(),
        });
        var game = new TestGame(map, 7);
        game.Board.OpenTile(new Position(3, 1));

        var usual = game.Board.Teams[0].Pirates.Single();

        // Act - нырок по стрелке в воду рядом с кораблём
        var moves = game.GetAvailableMoves();
        var diveMove = moves.Single(m => m.To.Position == new Position(2, 0) && !m.IsShipMoving);
        game.Turn(moves.IndexOf(diveMove));

        // Assert - пират плывёт в воде, корабль остаётся на месте
        Assert.Equal(new TilePosition(2, 0), usual.Position);
        Assert.Equal(new Position(3, 0), game.Board.Teams[0].ShipPosition);
    }

    [Fact]
    public void ShipNextToArrowIntoWater_DiveWithCoin_Turn_CoinDrownsAndShipStays()
    {
        // Arrange - пират с монетой на корабле, стрелка ведёт в воду рядом с кораблём
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.FourArrowsDiagonal(),
        });
        var game = new TestGame(map, 7);
        game.Board.OpenTile(new Position(3, 1));
        game.AddCoin(new TilePosition(3, 0));

        var usual = game.Board.Teams[0].Pirates.Single();

        // Act - нырок по стрелке с монетой
        var moves = game.GetAvailableMoves();
        var diveWithCoin = moves.Single(m => m.To.Position == new Position(2, 0) && m.WithCoin);
        game.Turn(moves.IndexOf(diveWithCoin));

        // Assert - монета утонула, пират плывёт в воде, корабль остаётся на месте
        Assert.Equal(new TilePosition(2, 0), usual.Position);
        Assert.Equal(new Position(3, 0), game.Board.Teams[0].ShipPosition);
        Assert.Equal(0, game.Board.Teams[0].Coins);
        Assert.Equal(0, game.Board.Map[new TilePosition(3, 0)].Coins);
        Assert.Equal(0, game.Board.Map[new TilePosition(2, 0)].Coins);
    }

    [Fact]
    public void UsualAndFridayOnShip_AnyMove_HasPirateWhoCanMakeIt()
    {
        // Arrange
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()), 7, 2);
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Friday);

        // Act - обычный пират высаживается и возвращается, Пятница остаётся на корабле
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(3, 1));
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 0));

        // Assert - для каждого хода есть пират команды, который может его сделать
        var moves = game.GetAvailableMoves();
        Assert.NotEmpty(moves);
        Assert.All(moves, move => Assert.NotEmpty(game.Board.GetMoveActors(0, move)));
    }

    [Fact]
    public void EnemyFridayInJungleAttacked_Turn_FridayStaysWithEnemyTeam()
    {
        // Arrange - Пятница противника в джунглях
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Jungle(),
            TileParams.Empty()
        ));
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2), type: PirateType.Friday);
        var friday = game.Board.Teams[1].Pirates.Single();

        // Act - высадка с корабля и заход в джунгли к Пятнице
        game.Turn();
        game.SetMoveAndTurn(2, 2);

        // Assert - в джунглях нет атаки, Пятница не переходит на сторону зашедшего пирата
        Assert.Equal(1, friday.TeamId);
        Assert.Equal(new TilePosition(2, 2), friday.Position);
        Assert.Contains(friday, game.Board.Teams[1].Pirates);
        Assert.Null(game.Board.DeadPirates);
        Assert.Contains(game.Board.Teams[0].Pirates, p => p.Position == new TilePosition(2, 2));
    }

    [Fact]
    public void TilesPacks_ReplaceOneEmptyTileWithFriday()
    {
        AssertPack(new ExtendedTilesPack(), 120, 10);
        AssertPack(new BasicTilesPack(), 117, 40, 0);
        AssertPack(new BasicExpansionTilesPack(), 139, 40);
        AssertPack(new TreasuryIslandTilesPack(), 117, 18);
        // в несбалансированном наборе пять Пятниц и нет пустых клеток
        AssertPack(new ImbalanceTilesPack(), 185, 0, 5);

        // в этих наборах пустых клеток нет
        AssertPack(new FastTilesPack(), 120, 0, 0);
        AssertPack(new AllGoldTilesPack(), 117, 0, 0);
    }

    [Fact]
    public void RandomMap_FridayTile_Rotated()
    {
        // Arrange - направления клетки Пятницы на случайных картах
        const int mapSize = 13;
        var directions = new List<DirectionType>();
        for (var mapId = 1; mapId <= 200; mapId++)
        {
            var randomMap = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Extended);
            directions.AddRange(GetAllLandPositions(mapSize)
                .Select(randomMap.GetNext)
                .Where(tile => tile.Type == TileType.Friday)
                .Select(tile => tile.Direction));
        }

        // Assert - направление задаёт генератор случайно: встречаются все четыре поворота
        Assert.Equal(4, directions.Distinct().Count());
    }

    [Fact]
    public void PirateNearOwnFriday_HasBottle_RumOnFridayMoveExists()
    {
        // Arrange - свой Пятница в месте высадки, у команды есть бутылка
        var game = CreateGameWithFriday(TileParams.Empty(), out _);
        game.Board.Teams[0].RumBottles = 1;

        // Act - пират с корабля на соседней клетке может потратить бутылку на Пятницу
        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnFriday &&
                                    m.From == new TilePosition(2, 0) &&
                                    m.To == new TilePosition(2, 1));

        // высадка на клетку Пятницы - координаты источника и цели совпадают
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));

        moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnFriday &&
                                    m.From == new TilePosition(2, 1) &&
                                    m.To == new TilePosition(2, 1));
    }

    [Fact]
    public void NoBottleOrPirateFarFromFriday_GetAvailableMoves_ReturnNoRumOnFridayMove()
    {
        // Arrange - у команды нет бутылок
        var game = CreateGameWithFriday(TileParams.Empty(), out _);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);

        // Arrange - пират в двух клетках от Пятницы
        var farGame = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        farGame.Turn();
        farGame.Board.OpenTile(new Position(2, 3));
        farGame.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Friday);
        farGame.Board.Teams[0].RumBottles = 1;

        // Act
        moves = farGame.GetAvailableMoves();

        // Assert - с расстояния в две клетки бутылку на Пятницу потратить нельзя
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);
    }

    [Fact]
    public void RumOnOwnFriday_Turn_FridayDisappearsAndTeamGetsExtraTurnWithoutRumMoves()
    {
        // Arrange - свой Пятница рядом с пиратом, у команды бутылка
        var game = CreateGameWithFriday(TileParams.Empty(), out var friday);
        game.Board.Teams[0].RumBottles = 1;

        // Act - используем бутылку на Пятнице
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove));

        // Assert - бутылка потрачена, Пятница исчез с карты и из команды,
        // очередь хода не меняется - та же команда ходит снова
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
        Assert.DoesNotContain(game.Board.Map[new TilePosition(2, 1)].Pirates, p => p == friday);
        Assert.Contains(friday, game.Board.DeadPirates);
        Assert.Equal(turnNumberBefore, game.TurnNumber);

        // в дополнительном ходе ходы за бутылку недоступны, обычные ходы остались
        var extraMoves = game.GetAvailableMoves();
        Assert.Contains(extraMoves, m => m.From == new TilePosition(2, 0) && m.To == new TilePosition(2, 1));
        Assert.DoesNotContain(extraMoves, m => m.WithRumBottle);
        Assert.DoesNotContain(extraMoves, m => m.WithRumOnMissioner);
        Assert.DoesNotContain(extraMoves, m => m.WithRumOnFriday);
        Assert.DoesNotContain(extraMoves, m => m.WithBuyTile);

        // Act - дополнительный ход: пират высаживается в месте высадки
        game.SetMoveAndTurn(2, 1);

        // Assert - после дополнительного хода очередь ушла дальше
        Assert.Equal(turnNumberBefore + 1, game.TurnNumber);
    }

    [Fact]
    public void RumOnEnemyFriday_Turn_EnemyFridayDisappearsAndTeamGetsExtraTurn()
    {
        // Arrange - Пятница противника рядом с нашим пиратом на корабле, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 1), type: PirateType.Friday);
        var enemyFriday = game.Board.Teams[1].Pirates.Single();
        game.Board.Teams[0].RumBottles = 1;

        // Act - бутылку можно потратить и на чужую Пятницу
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        Assert.Equal(new TilePosition(2, 0), rumMove.From);
        Assert.Equal(new TilePosition(2, 1), rumMove.To);

        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove));

        // Assert - чужой Пятница исчез, бутылка потрачена,
        // наша команда получила ещё один ход
        Assert.Contains(enemyFriday, game.Board.DeadPirates);
        Assert.Empty(game.Board.Teams[1].Pirates);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(turnNumberBefore, game.TurnNumber);
    }

    [Fact]
    public void BenGunnAndFallenMissionerCanUseRumOnFriday_FridayAndNormalMissionerCanNot()
    {
        // Arrange - Пятница на соседней клетке, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.KillPirate(game.Board.Teams[0].Pirates.Single());

        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Act - Бен Ганн на соседней клетке
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.BenGunn);
        var bengunn = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.BenGunn);

        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday);

        // Assert - Бен Ганн может потратить бутылку на Пятницу
        Assert.Equal(new TilePosition(2, 1), rumMove.From);
        Assert.Equal(new TilePosition(2, 2), rumMove.To);
        Assert.True(game.Board.CanMakeMove(bengunn, rumMove));

        // Act - на место Бен Ганна приходит обычный миссионер
        game.KillPirate(bengunn);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);

        moves = game.GetAvailableMoves();

        // Assert - миссионер в обычном состоянии не может потратить бутылку на Пятницу
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);
        Assert.False(game.Board.CanMakeMove(missioner, rumMove));

        // Act - миссионер спивается
        missioner.IsFallen = true;
        moves = game.GetAvailableMoves();

        // Assert - спившийся миссионер играет как обычный пират и может потратить бутылку
        Assert.Contains(moves, m => m.WithRumOnFriday && m.From == new TilePosition(2, 1));
        Assert.True(game.Board.CanMakeMove(missioner, rumMove));

        // Act - на место миссионера приходит второй Пятница
        game.KillPirate(missioner);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Position == new TilePosition(2, 1));

        moves = game.GetAvailableMoves();

        // Assert - Пятница не может потратить бутылку на Пятницу
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);
        Assert.False(game.Board.CanMakeMove(friday, rumMove));
    }

    [Fact]
    public void SubTurnOnArrow_GetAvailableMoves_ReturnNoRumOnFridayMove()
    {
        // Arrange - Пятница на соседней клетке, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(), TileParams.OneArrowUp(), TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.AddOwnTeamPirate(new TilePosition(1, 2), PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Assert - в начале хода бутылку на Пятницу потратить можно
        Assert.Contains(game.GetAvailableMoves(), m => m.WithRumOnFriday);

        // Act - пират заходит на стрелку и оказывается в середине составного хода
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));
        var moves = game.GetAvailableMoves();

        // Assert - в продолжении составного хода бутылку на Пятницу потратить нельзя
        Assert.Contains(moves, m => m.From == new TilePosition(2, 2));
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);
    }

    [Fact]
    public void CannabisActive_GetAvailableMoves_ReturnNoRumOnFridayMove()
    {
        // Arrange - Пятница и пират рядом, у команды бутылка
        var game = CreateGameWithFriday(TileParams.Cannabis(), out _);
        game.Board.Teams[0].RumBottles = 1;

        // Assert - до травы бутылку на Пятницу потратить можно
        Assert.Contains(game.GetAvailableMoves(), m => m.WithRumOnFriday);

        // обычный пират высаживается и заходит на хи-хи траву
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));

        // Act - ход за чужую команду
        var moves = game.GetAvailableMoves();

        // Assert - во время действия травы бутылку на Пятницу потратить нельзя
        Assert.Contains(moves, m => m.From == new TilePosition(2, 2));
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);
    }

    [Fact]
    public void TrappedPirateUsesRumOnFriday_Turn_FridayDisappearsAndTeamGetsExtraTurn()
    {
        // Arrange - обычный пират в ловушке, Пятница на соседней клетке, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Trap(),
            TileParams.Empty()
        ), piratesPerPlayer: 2);

        // высадка с корабля и заход в ловушку
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        var trapped = game.Board.Teams[0].Pirates.Single(p => p.IsInTrap);

        // Пятница на соседней клетке
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Act - пират в ловушке тратит бутылку на Пятницу
        // (второму пирату на корабле тоже предлагается такой ход - Пятница рядом с кораблём)
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday && m.From == new TilePosition(2, 2));
        Assert.Equal(new TilePosition(2, 2), rumMove.From);
        Assert.Equal(new TilePosition(2, 1), rumMove.To);
        Assert.Equal(friday.Id, rumMove.TargetPirateId);

        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove), trapped.Id);

        // Assert - Пятница исчез, бутылка потрачена, пират остался в ловушке,
        // очередь хода не меняется - та же команда ходит снова
        Assert.Contains(friday, game.Board.DeadPirates);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.True(trapped.IsInTrap);
        Assert.Equal(new TilePosition(2, 2), trapped.Position);
        Assert.Equal(turnNumberBefore, game.TurnNumber);

        // в дополнительном ходе ходы за бутылку недоступны, второй пират может высадиться
        var extraMoves = game.GetAvailableMoves();
        Assert.DoesNotContain(extraMoves, m => m.WithRumBottle);
        Assert.DoesNotContain(extraMoves, m => m.WithRumOnFriday);
        Assert.Contains(extraMoves, m => m.From == new TilePosition(2, 0) && m.To == new TilePosition(2, 1));
    }

    [Fact]
    public void DrunkPirateUsesRumOnFriday_Turn_FridayDisappearsAndTeamGetsExtraTurn()
    {
        // Arrange - обычный пират на бочке с ромом, Пятница на соседней клетке, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.RumBarrel(),
            TileParams.Empty()
        ), piratesPerPlayer: 2);

        // высадка с корабля и заход на бочку
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        var drunk = game.Board.Teams[0].Pirates.Single(p => p.IsDrunk);

        // Пятница на соседней клетке
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Act - пьяный пират тратит бутылку на Пятницу
        var moves = game.GetAvailableMoves();
        var rumMove = Assert.Single(moves, m => m.From == new TilePosition(2, 2));
        Assert.True(rumMove.WithRumOnFriday);
        Assert.Equal(friday.Id, rumMove.TargetPirateId);

        var turnNumberBefore = game.TurnNumber;
        game.Turn(moves.IndexOf(rumMove), drunk.Id);

        // Assert - Пятница исчез, бутылка потрачена, пират остался пьяным,
        // очередь хода не меняется - та же команда ходит снова
        Assert.Contains(friday, game.Board.DeadPirates);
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
    public void TrappedPirateNearOwnFriday_GetAvailableMoves_ReturnTrapExitAndRumOnFridayMoves()
    {
        // Arrange - карта extended на одну команду: в месте высадки 2 бутылки рома,
        // ближе к центру - Пятница, ещё ближе к центру - ловушка
        const int mapSize = 13;
        var landing = new Position((mapSize - 1) / 2, 1);
        var map = new TestMapGenerator(1, mapSize, TilesPackFactory.Extended)
            .SetTile(landing, TileParams.RumBottle(2))
            .SetTile(new Position(landing.X, landing.Y + 1), TileParams.Friday())
            .SetTile(new Position(landing.X, landing.Y + 2), TileParams.Trap());
        var game = new TestGame(map, mapSize);
        var landingPosition = new TilePosition(landing);
        var fridayPosition = new TilePosition(landing.X, landing.Y + 1);
        var trapPosition = new TilePosition(landing.X, landing.Y + 2);

        // Act - высадка открывает 2 бутылки рома
        game.SetMoveAndTurn(landing.X, landing.Y);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        Assert.Equal(2, game.Board.Teams[0].RumBottles);

        // тем же пиратом без монеты ближе к центру - открываем Пятницу
        game.SetMoveAndTurn(landingPosition, fridayPosition, usual);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // тем же пиратом ближе к центру - попадаем в ловушку
        game.SetMoveAndTurn(fridayPosition, trapPosition, usual);

        // Assert - пират в ловушке, Пятница остался на соседней клетке, обе бутылки у команды
        Assert.True(usual.IsInTrap);
        Assert.Equal(trapPosition, usual.Position);
        Assert.Equal(fridayPosition, friday.Position);
        Assert.Equal(2, game.Board.Teams[0].RumBottles);
        Assert.Equal(3, game.TurnNumber);

        // Act - ходы пирата из ловушки на клетку Пятницы
        var moves = game.GetAvailableMoves()
            .Where(m => m.From == trapPosition && m.To == fridayPosition)
            .ToList();

        // Assert - за бутылку рома предлагаются два хода: выход из ловушки и использование рома на Пятнице
        Assert.Contains(moves, m => m.WithRumBottle);
        Assert.Contains(moves, m => m.WithRumOnFriday && m.TargetPirateId == friday.Id);
    }

    [Fact]
    public void TrappedPirateNearEnemyFriday_NoUsualMoves_GetAvailableMoves_ReturnNoRumOnFridayMove()
    {
        // Arrange - обычный пират в ловушке, рядом Пятница противника, у команды бутылка:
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

        // Пятница противника на соседней клетке
        game.Board.OpenTile(new Position(1, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 2), type: PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - за бутылку предлагаются только выходы из ловушки:
        // обычных ходов у команды нет, тратить бутылку на Пятницу нельзя
        Assert.NotEmpty(moves);
        Assert.All(moves, m => Assert.True(m.WithRumBottle));

        // Arrange - на корабль встаёт второй пират
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Usual);

        // Act
        moves = game.GetAvailableMoves();

        // Assert - у команды появились обычные ходы, ром на Пятницу предлагается
        Assert.Contains(moves, m => m.WithRumBottle);
        Assert.Contains(moves, m => m.WithRumOnFriday);
        Assert.Contains(moves, m => !m.WithRumBottle && !m.WithRumOnFriday);
    }

    [Fact]
    public void FridayInOneHole_GetAvailableMoves_ReturnNoRumOnFridayMove()
    {
        // Arrange
        var emptyHoleLineMap = new TwoTileMapGenerator(
            TileParams.Empty(),
            TileParams.Hole()
        );
        var game = new TestGame(emptyHoleLineMap);

        // Act - высадка с корабля на пустое поле,
        // добавляем Пятницу рядом с пиратом и бутылку с ромом
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        game.Board.Teams[0].RumBottles = 1;

        // Assert - пока Пятница не в пещере, ром на Пятницу доступен
        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithRumOnFriday);

        // Act - Пятница заходит в единственную пещеру и застревает
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2), friday);

        // Assert - застрявший Пятница не может быть целью использования рома
        Assert.True(friday.IsInHole);
        moves = game.GetAvailableMoves();
        Assert.DoesNotContain(moves, m => m.WithRumOnFriday);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void AfterRumOnMissioner_GetAvailableMoves_ReturnNoRumOnFridayMove()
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
        Assert.Contains(moves, m => m.WithRumOnFriday);

        // Act - используем бутылку на миссионере
        var rumMove = moves.Single(m => m.WithRumOnMissioner);
        game.Turn(moves.IndexOf(rumMove));

        // Act - дополнительный ход после использования рома на миссионере
        var extraMoves = game.GetAvailableMoves();

        // Assert - бутылка осталась, но в дополнительном ходе потратить её на Пятницу нельзя
        Assert.Equal(1, game.Board.Teams[0].RumBottles);
        Assert.Contains(extraMoves, m => m.WithRumOnFriday == false);
        Assert.DoesNotContain(extraMoves, m => m.WithRumOnFriday);
    }

    [Fact]
    public void RumOnFridayInTwoPlayersInTeamMode_Turn_BottlesSpentInBothAlliedTeams()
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

        // команда 0 высаживается на берег, Пятница присоединяется к её пирату
        game.Turn();
        game.AddPirate(0, new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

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
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        if (game.CurrentPlayer is IHumanPlayer currentHumanPlayer)
            currentHumanPlayer.SetMove(moves.IndexOf(rumMove), null);
        game.Turn();

        // Assert - Пятница исчез, бутылка потрачена из общего запаса альянса: у обеих команд по нулям
        Assert.DoesNotContain(game.Board.Teams[0].Pirates, p => p.Type == PirateType.Friday);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(0, game.Board.Teams[2].RumBottles);
    }

    [Fact]
    public void RumOnAllyFridayInTwoPlayersInTeamMode_Turn_AllyFridayDisappears()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники, Пятница принадлежит союзнику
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

        // команда 0 высаживается на берег, Пятница союзника встает на ту же клетку
        game.Turn();
        game.AddPirate(2, new TilePosition(2, 1), PirateType.Friday);

        // Act - доходим до хода команды 0
        for (var i = 0; i < 3; i++)
        {
            if (game.CurrentPlayer is IHumanPlayer humanPlayer)
                humanPlayer.SetMove(0, null);
            game.Turn();
        }
        Assert.Equal(0, game.CurrentTeamId);

        game.Board.Teams[0].RumBottles = 1;
        game.Board.Teams[2].RumBottles = 1;

        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        Assert.Equal(new TilePosition(2, 1), rumMove.From);
        Assert.Equal(new TilePosition(2, 1), rumMove.To);
        if (game.CurrentPlayer is IHumanPlayer currentHumanPlayer)
            currentHumanPlayer.SetMove(moves.IndexOf(rumMove), null);
        game.Turn();

        // Assert - Пятница союзника исчезла, бутылка потрачена из запаса обеих команд
        Assert.DoesNotContain(game.Board.Teams[2].Pirates, p => p.Type == PirateType.Friday);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(0, game.Board.Teams[2].RumBottles);
    }

    [Fact]
    public void UseRumOnFridayAction_WhenOnlyAllyHasBottle_Act_SpendsAllyBottle()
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
        game.AddPirate(0, new TilePosition(2, 1), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        var usual = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);

        // у команды 0 бутылок нет, единственная бутылка у команды-союзника
        game.Board.Teams[2].RumBottles = 1;

        // Act - тратим бутылку союзника на Пятницу
        new UseRumOnFridayAction(friday.Id).Act(game, usual);

        // Assert - бутылка союзника потрачена, счётчики не ушли в минус, Пятница исчез
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(0, game.Board.Teams[2].RumBottles);
        Assert.Contains(friday, game.Board.DeadPirates);
    }

    [Fact]
    public void TwoFridaysOnOneCell_GetAvailableMoves_ReturnRumMoveForEach()
    {
        // Arrange - две Пятницы на одной клетке, рядом обычный пират с бутылкой
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var fridays = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday).ToList();
        game.Board.Teams[0].RumBottles = 1;

        // Act
        var rumMoves = game.GetAvailableMoves().Where(m => m.WithRumOnFriday).ToList();

        // Assert - движок предлагает отдельный ход на каждую Пятницу
        Assert.Equal(2, rumMoves.Count);
        Assert.All(rumMoves, m => Assert.Equal(new TilePosition(2, 1), m.To));
        Assert.Contains(rumMoves, m => m.TargetPirateId == fridays[0].Id);
        Assert.Contains(rumMoves, m => m.TargetPirateId == fridays[1].Id);
    }

    [Fact]
    public void TwoFridaysOnOneCell_TurnWithRumOnOne_OnlyTargetDies()
    {
        // Arrange - две Пятницы на одной клетке, рядом обычный пират с бутылкой
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        var fridays = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday).ToList();
        game.Board.Teams[0].RumBottles = 1;

        // Act - тратим бутылку на второго Пятницу
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday && m.TargetPirateId == fridays[1].Id);
        game.Turn(moves.IndexOf(rumMove));

        // Assert - исчез только выбранный Пятница
        List<Pirate> dead = game.Board.DeadPirates ?? [];
        Assert.Contains(dead, p => p == fridays[1]);
        Assert.DoesNotContain(dead, p => p == fridays[0]);
        Assert.Contains(fridays[0], game.Board.Teams[0].Pirates);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void TwoFridaysOnNearCells_TurnWithRumOnOne_OnlyTargetDies()
    {
        // Arrange - Пятница с обычным пиратом на одной клетке, второй Пятница на соседней, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Empty(),
            TileParams.Empty()
        ));
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var fridays = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday).ToList();
        game.Board.Teams[0].RumBottles = 1;

        // Act - движок предлагает ход на каждую Пятницу, тратим бутылку на втором Пятнице
        var moves = game.GetAvailableMoves();
        var rumMoves = moves.Where(m => m.WithRumOnFriday).ToList();
        Assert.Equal(2, rumMoves.Count);
        Assert.Contains(rumMoves, m => m.To == new TilePosition(2, 1) && m.TargetPirateId == fridays[0].Id);
        Assert.Contains(rumMoves, m => m.To == new TilePosition(2, 2) && m.TargetPirateId == fridays[1].Id);
        var rumMove = rumMoves.Single(m => m.TargetPirateId == fridays[1].Id);
        game.Turn(moves.IndexOf(rumMove));

        // Assert - исчез только выбранный Пятница
        List<Pirate> dead = game.Board.DeadPirates ?? [];
        Assert.Contains(dead, p => p == fridays[1]);
        Assert.Contains(fridays[0], game.Board.Teams[0].Pirates);
    }

    /// <summary>
    /// Игра, где Пятница стоит в месте высадки, обычный пират вернулся на корабль,
    /// центральная линия карты состоит из клеток middleLineTile,
    /// за ней - клетки topLineTile (по умолчанию пустые)
    /// </summary>
    private static TestGame CreateGameWithFriday(
        TileParams middleLineTile, out Pirate friday, TileParams? topLineTile = null)
    {
        var map = new ThreeTileMapGenerator(TileParams.Empty(), middleLineTile, topLineTile ?? TileParams.Empty());
        var game = new TestGame(map);

        // высадка с корабля открывает клетку в месте высадки, возвращаем пирата на корабль
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);

        friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        return game;
    }

    /// <summary>
    /// Игра на карте 5x5 (суша - крест из пяти клеток): маяк в месте высадки,
    /// в центре карты - клетка centerTile, слева - leftTile, наверху - монета,
    /// чтобы игра не закончилась открытием всей карты;
    /// Пятница высаживается с корабля на маяк, просмотры с маяка ещё не сделаны
    /// </summary>
    private static TestGame CreateGameWithFridayOnLighthouse(
        TileParams centerTile, TileParams leftTile, out Pirate friday)
    {
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(2, 1)] = TileParams.Lighthouse(),
            [new Position(2, 2)] = centerTile,
            [new Position(1, 2)] = leftTile,
            [new Position(2, 3)] = TileParams.Coin(),
        });
        var game = new TestGame(map);
        game.AddOwnTeamPirate(new TilePosition(2, 0), PirateType.Friday);
        friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // высадка с корабля на маяк
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1), friday);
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
    /// Игра на карте 7x7: Пятница на маяке в месте высадки,
    /// за маяком закрытая стрелка или лёд passThroughTile, за ними бутылки с ромом -
    /// их открывает маяк, стрелку или лёд он не смотрит
    /// </summary>
    private static TestGame CreateGameWithFridayOnLighthouseBeforeClosedPassThrough(
        TileParams passThroughTile, int bottles, out Pirate friday)
    {
        var map = new FixedMapGenerator(new Dictionary<Position, TileParams>
        {
            [new Position(3, 1)] = TileParams.Lighthouse(),
            [new Position(3, 2)] = passThroughTile,
            [new Position(3, 3)] = TileParams.RumBottle(bottles),
        });
        var game = new TestGame(map, 7);
        game.AddOwnTeamPirate(new TilePosition(3, 0), PirateType.Friday);
        friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);

        // высадка на маяк и просмотры с него: бутылки и три клетки в стороне от стрелки или льда
        game.SetMoveAndTurn(new TilePosition(3, 0), new TilePosition(3, 1), friday);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(3, 3), friday);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(1, 2), friday);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(2, 1), friday);
        game.SetMoveAndTurn(new TilePosition(3, 1), new TilePosition(2, 2), friday);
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
            throw new System.NotSupportedException("No unassigned tiles");
    }

    private static void AssertPack(ITilesPack pack, int totalTiles, int emptyTiles, int fridayTiles = 1)
    {
        Assert.Equal(totalTiles, pack.AllTiles.Length);
        Assert.Equal(fridayTiles, pack.AllTiles.Count(t => t.Type == TileType.Friday));
        Assert.Equal(emptyTiles, pack.AllTiles.Count(t => t.Type == TileType.Empty));
    }
}

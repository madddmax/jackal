using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class RumBottleTests
{
    [Fact]
    public void OneRum_GetAvailableMoves_ReturnNearestMovesAndOneRumBottel()
    {
        // Arrange
        var oneRumOnlyMap = new OneTileMapGenerator(
            TileParams.RumBottle()
        );
        var game = new TestGame(oneRumOnlyMap);
        
        // Act - высадка с корабля на бутылку с ромом
        game.Turn();
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода на соседние клетки в месте высадки и одна бутылка с ромом
        Assert.Equal(4, moves.Count);
        Assert.Equal(1, game.Board.Teams.Single().RumBottles);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void TwoRum_GetAvailableMoves_ReturnNearestMovesAndTwoRumBottels()
    {
        // Arrange
        var twoRumOnlyMap = new OneTileMapGenerator(
            TileParams.RumBottle(2)
        );
        var game = new TestGame(twoRumOnlyMap);
        
        // Act - высадка с корабля на две бутылки с ромом
        game.Turn();
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода на соседние клетки в месте высадки и две бутылки с ромом
        Assert.Equal(4, moves.Count);
        Assert.Equal(2, game.Board.Teams.Single().RumBottles);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void ThreeRum_GetAvailableMoves_ReturnNearestMovesAndThreeRumBottels()
    {
        // Arrange
        var threeRumOnlyMap = new OneTileMapGenerator(
            TileParams.RumBottle(3)
        );
        var game = new TestGame(threeRumOnlyMap);
        
        // Act - высадка с корабля на три бутылки с ромом
        game.Turn();
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода на соседние клетки в месте высадки и три бутылки с ромом
        Assert.Equal(4, moves.Count);
        Assert.Equal(3, game.Board.Teams.Single().RumBottles);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void RumBottleThenTrap_GetAvailableMoves_ReturnNearestMovesWithRumBottle()
    {
        // Arrange
        var rumBottleTrapLineMap = new TwoTileMapGenerator(
            TileParams.RumBottle(),
            TileParams.Trap()
        );
        var game = new TestGame(rumBottleTrapLineMap);
        
        // Act - высадка с корабля на бутылку с ромом
        game.Turn();
        
        // выбираем ход - вперед на ловушку
        game.SetMoveAndTurn(2, 2);
        
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода из ловушки за бутылку рома на соседние клетки
        Assert.Equal(4, moves.Count);
        Assert.Equal(new TilePosition(2, 2), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 1),
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.Equal(4, moves.Count(m => m.WithRumBottle));
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void RumBottleThenSpinning_GetAvailableMoves_ReturnNearestMovesWithRumBottleAndOneSpinningMove()
    {
        // Arrange
        var rumBottleSpinningLineMap = new TwoTileMapGenerator(
            TileParams.RumBottle(),
            TileParams.SpinningMount()
        );
        var game = new TestGame(rumBottleSpinningLineMap);
        
        // Act - высадка с корабля на бутылку с ромом
        game.Turn();
        
        // выбираем ход - вперед на гору
        game.SetMoveAndTurn(2, 2);
        
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 5 ходов: 4 из горы за бутылку рома на соседние клетки и 1 ход по горе 
        Assert.Equal(5, moves.Count);
        Assert.Equal(new TilePosition(2, 2, 4), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 1),
                new(2, 3),
                new(3, 2),
                new(2,2, 3)
            },
            moves.Select(m => m.To)
        );
        Assert.Equal(4, moves.Count(m => m.WithRumBottle));
        Assert.Equal(1, moves.Count(m => !m.WithRumBottle));
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void RumExitFromSpinningByCrocodile_GetAvailableMoves_ReturnMoveToSameSpinningTile()
    {
        // Arrange - пират с бутылкой рома на горе, рядом открытый крокодил
        var map = new FixedMapGenerator(
            new Dictionary<Position, TileParams>
            {
                [new Position(2, 2)] = TileParams.SpinningMount(),
                [new Position(2, 3)] = TileParams.Crocodile(),
            },
            []);
        var game = new TestGame(map);

        // Act - высадка с корабля, заходим на гору и спускаемся на уровень ниже
        game.Turn();
        var pirate = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        game.Board.Teams[0].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));
        game.SetMoveAndTurn(new TilePosition(2, 2, 4), new TilePosition(2, 2, 3));
        game.Board.OpenTile(new Position(2, 3));

        var moves = game.GetAvailableMoves();

        // Assert - выход за бутылку через крокодила - ход на ту же клетку горы, на верхний уровень:
        // по совпадению клетки цели с клеткой пирата клиент отличает его от спуска на уровень ниже
        // и просит подтверждение
        var crocodileReturn = Assert.Single(moves, m => m.WithRumBottle && m.To.Position == m.From.Position);
        Assert.Equal(new TilePosition(2, 2, 3), crocodileReturn.From);
        Assert.Equal(new TilePosition(2, 2, 4), crocodileReturn.To);
        Assert.Null(crocodileReturn.Prev);

        // остальные выходы за бутылку ведут на соседние клетки (на карте 5x5 их три - крокодил четвёртый),
        // обычный ход - на уровень ниже
        Assert.Equal(3, moves.Count(m => m.WithRumBottle && m.To.Position != m.From.Position));
        Assert.Equal(new TilePosition(2, 2, 2), Assert.Single(moves, m => !m.WithRumBottle).To);

        // Act - выходим за бутылку через крокодила
        game.Turn(moves.IndexOf(crocodileReturn), pirate.Id);

        // Assert - пират вернулся на верхний уровень горы, бутылка потрачена
        Assert.Equal(new TilePosition(2, 2, 4), pirate.Position);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
    }

    /// <summary>
    /// Пират с бутылкой рома на начальном уровне горы, рядом людоед, на нём свой Пятница
    /// </summary>
    private static (TestGame Game, Pirate Pirate, Pirate Friday) StartOnSpinningNearCannibalWithFriday()
    {
        var map = new FixedMapGenerator(
            new Dictionary<Position, TileParams>
            {
                [new Position(2, 2)] = TileParams.SpinningMount(),
                [new Position(2, 3)] = TileParams.Cannibal(),
            },
            []);
        var game = new TestGame(map);

        // высадка с корабля, заходим на гору
        game.Turn();
        var pirate = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Usual);
        game.Board.Teams[0].RumBottles = 1;
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.AddOwnTeamPirate(new TilePosition(2, 3), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        return (game, pirate, friday);
    }

    [Fact]
    public void PirateOnSpinningNearFridayOnCannibal_GetAvailableMoves_ReturnRumExitAndRumOnFridayMoves()
    {
        // Arrange
        var (game, pirate, friday) = StartOnSpinningNearCannibalWithFriday();

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - на клетку людоеда ведут два хода за бутылку:
        // выход с горы шагом и ром на Пятнице
        var cannibalMoves = moves.Where(m => m.To == new TilePosition(2, 3)).ToList();
        Assert.Equal(2, cannibalMoves.Count);
        Assert.All(cannibalMoves, m => Assert.Equal(new TilePosition(2, 2, 4), m.From));
        var rumExit = Assert.Single(cannibalMoves, m => m.WithRumBottle);
        var rumOnFriday = Assert.Single(cannibalMoves, m => m.WithRumOnFriday);
        Assert.Equal(friday.Id, rumOnFriday.TargetPirateId);

        // Act - выходим за бутылку шагом на людоеда
        game.Turn(moves.IndexOf(rumExit), pirate.Id);

        // Assert - пират погиб на людоеде, бутылка потрачена, Пятница жив
        Assert.DoesNotContain(pirate, game.Board.Teams[0].Pirates);
        Assert.Contains(friday, game.Board.Teams[0].Pirates);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
    }

    [Fact]
    public void RumOnFridayOnCannibal_Turn_FridayDiesAndPirateStaysOnSpinning()
    {
        // Arrange
        var (game, pirate, friday) = StartOnSpinningNearCannibalWithFriday();

        // Act - тратим ром на Пятницу
        var moves = game.GetAvailableMoves();
        var rumOnFriday = Assert.Single(moves, m => m.WithRumOnFriday);
        game.Turn(moves.IndexOf(rumOnFriday), pirate.Id);

        // Assert - Пятница погиб, пират остался на горе, бутылка потрачена,
        // у команды дополнительный ход - номер хода не изменился
        Assert.DoesNotContain(friday, game.Board.Teams[0].Pirates);
        Assert.Contains(pirate, game.Board.Teams[0].Pirates);
        Assert.Equal(new TilePosition(2, 2, 4), pirate.Position);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void LighthouseThenSearchRumBottles_GetAvailableMoves_ReturnNearestMovesAndNoRumBottles()
    {
        // Arrange
        var rumBottleTrapLineMap = new TwoTileMapGenerator(
            TileParams.Lighthouse(),
            TileParams.RumBottle()
        );
        var game = new TestGame(rumBottleTrapLineMap);
        
        // Act - высадка с корабля на маяк
        game.Turn();
        
        // по очереди смотрим неизвестные клетки с бутылками
        game.Turn(); // 1
        game.Turn(); // 2
        game.Turn(); // 3
        game.Turn(); // 4
        
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода на соседние клетки в месте высадки и 0 бутылок с ромом
        Assert.Equal(4, moves.Count);
        Assert.Equal(new TilePosition(2, 1), moves.First().From);
        Assert.Equal(0, game.Board.Teams.Single().RumBottles);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void LighthouseOpenedRumBottles_PirateStepsOnTile_GetsBottles()
    {
        // Arrange - маяк в месте высадки, рядом две бутылки с ромом;
        // наверху монета, чтобы игра не закончилась открытием всей карты
        var map = new FixedMapGenerator(
            new Dictionary<Position, TileParams>
            {
                [new Position(2, 1)] = TileParams.Lighthouse(),
                [new Position(2, 2)] = TileParams.RumBottle(2),
                [new Position(2, 3)] = TileParams.Coin(),
            },
            []);
        var game = new TestGame(map);
        
        // Act - высадка с корабля на маяк, смотрим маяком бутылки и остальные клетки
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 2);
        game.SetMoveAndTurn(1, 2);
        game.SetMoveAndTurn(3, 2);
        game.SetMoveAndTurn(2, 3);
        
        // Assert - бутылки открыты, но остались на клетке: она ещё не использована
        var rumTile = game.Board.Map[2, 2];
        Assert.Equal(TileType.RumBottle, rumTile.Type);
        Assert.Equal(2, rumTile.Code);
        Assert.False(rumTile.Used);
        Assert.Equal(0, game.Board.Teams.Single().RumBottles);
        
        // Act - обычный пират заходит на клетку с бутылками
        game.SetMoveAndTurn(2, 2);
        
        // Assert - бутылки переходят к команде, клетка использована
        Assert.Equal(2, game.Board.Teams.Single().RumBottles);
        Assert.True(rumTile.Used);
    }
}
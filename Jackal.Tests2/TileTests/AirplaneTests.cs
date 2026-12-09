using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class AirplaneTests
{
    [Fact]
    public void OneAirplane_GetAvailableMoves_ReturnIslandTilesAndStay()
    {
        // Arrange
        var airplaneOnlyMap = new OneTileMapGenerator(TileParams.Airplane());
        var game = new TestGame(airplaneOnlyMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        var moves = game.GetAvailableMoves();
        
        // Assert - все поле 5 клеток, включая отказ от полета,
        // прямого перелета на свой корабль нет
        Assert.Equal(5, moves.Count);
        Assert.Equal(new TilePosition(2, 1), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2), 
                new(2, 1), // остаться на клетке самолета
                new(2, 2),
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 1)).WithAirplaneStay);
        Assert.Equal(0, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenNextAirplane_GetAvailableMoves_ReturnIslandTilesAndStay()
    {
        // Arrange
        var airplaneOnlyMap = new OneTileMapGenerator(TileParams.Airplane());
        var game = new TestGame(airplaneOnlyMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        // выбираем ход - вперед на следующий самолет
        game.SetMoveAndTurn(2, 2);

        var moves = game.GetAvailableMoves();
        
        // Assert - все поле 5 клеток, включая отказ от полета,
        // прямого перелета на свой корабль нет
        Assert.Equal(5, moves.Count);
        Assert.Equal(new TilePosition(2, 2), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2), 
                new(2, 1), // использованный самолет
                new(2, 2), // остаться на клетке самолета
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 2)).WithAirplaneStay);
        Assert.Equal(0, game.TurnNumber);
    }
    
    // TODO-TEST AirplaneThenNextAirplaneThenPrevAirplane_GetAvailableMoves_ReturnAroundFirstAirplaneTiles()
    
    [Fact]
    public void AirplaneThenIce_GetAvailableMoves_ReturnIslandTilesExceptOpenIce()
    {
        // Arrange
        var airplaneIceLineMap = new TwoTileMapGenerator(
            TileParams.Airplane(),
            TileParams.Ice()
        );
        
        var game = new TestGame(airplaneIceLineMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        // выбираем ход - вперед на лед
        game.SetMoveAndTurn(2, 2);

        var moves = game.GetAvailableMoves();
        
        // Assert - с открытого льда полет продолжается на все клетки острова, кроме самого льда
        Assert.Equal(4, moves.Count);
        Assert.Equal(new TilePosition(2, 2), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2), 
                new(2, 1), // использованный самолет
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.Equal(0, game.TurnNumber);
    }
    
    [Theory]
    [InlineData(2, 2)]
    [InlineData(1, 2)]
    [InlineData(3, 2)]
    [InlineData(2, 3)]
    public void AirplaneThenOpenIce_GetAvailableMoves_ReturnSameTileMove(int iceX, int iceY)
    {
        // Arrange - на острове уже открытый лёд
        var map = new FixedMapGenerator(
            new Dictionary<Position, TileParams>
            {
                [new Position(2, 1)] = TileParams.Airplane(),
                [new Position(iceX, iceY)] = TileParams.Ice()
            },
            []
        );
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(iceX, iceY));
        
        // Act - высадка с корабля на самолет
        game.Turn();

        var moves = game.GetAvailableMoves();
        
        // Assert - перелет на открытый лёд не увозит пирата скольжением: по правилам самолёт,
        // попавший на лёд, может слетать ещё раз, в том числе обратно на клетку самолёта, -
        // это отдельный ход с возвратом на ту же клетку;
        // на клетку льда хода нет, на остальные клетки острова - по одному ходу,
        // отдельно доступен отказ от полета
        Assert.Equal(5, moves.Count);
        var iceMove = Assert.Single(moves, m => m.To == new TilePosition(2, 1) && m.WithAirplaneStay == false);
        Assert.Equal(new TilePosition(2, 1), iceMove.From);
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 1) && m.WithAirplaneStay).WithAirplaneStay);
        Assert.DoesNotContain(moves, m => m.To.Position == new Position(iceX, iceY));
        Assert.Equal(3, moves.Count(m => m.To.Position != new Position(2, 1)));

        // Act - перелетаем на лёд и обратно
        game.Turn(moves.IndexOf(iceMove));
        
        // Assert - пират на месте, самолет израсходован
        var pirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 1), pirate.Position);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenNewIceThenBack_Turn_ReturnBackToAirplane()
    {
        // Arrange
        var airplaneIceLineMap = new TwoTileMapGenerator(
            TileParams.Airplane(),
            TileParams.Ice()
        );
        
        var game = new TestGame(airplaneIceLineMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        // выбираем ход - вперед на закрытый лёд: самолетом открыли лёд, полет продолжается
        game.SetMoveAndTurn(2, 2);

        // вторым полетом возвращаемся на клетку самолета
        game.SetMoveAndTurn(2, 1);
        
        // Assert - пират на клетке самолета, самолет израсходован
        var pirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 1), pirate.Position);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenCrocodile_Turn_ReturnBackToAirplane()
    {
        // Arrange
        var airplaneCrocodileLineMap = new TwoTileMapGenerator(
            TileParams.Airplane(),
            TileParams.Crocodile()
        );
        
        var game = new TestGame(airplaneCrocodileLineMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        // выбираем ход - вперед на закрытого крокодила
        game.SetMoveAndTurn(2, 2);

        var moves = game.GetAvailableMoves();
        
        // Assert - крокодил вернул пирата на самолет
        var returnMove = Assert.Single(moves);
        Assert.Equal(new TilePosition(2, 2), returnMove.From);
        Assert.Equal(new TilePosition(2, 1), returnMove.To);

        game.SetMoveAndTurn(2, 1);
        
        var pirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 1), pirate.Position);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenOpenCrocodile_GetAvailableMoves_ReturnSameTileMove()
    {
        // Arrange - рядом с самолетом открытый крокодил
        var map = new FixedMapGenerator(
            new Dictionary<Position, TileParams>
            {
                [new Position(2, 1)] = TileParams.Airplane(),
                [new Position(2, 2)] = TileParams.Crocodile()
            },
            []
        );
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(2, 2));
        
        // Act - высадка с корабля на самолет
        game.Turn();

        var moves = game.GetAvailableMoves();
        
        // Assert - перелет на крокодила возвращает на ту же клетку,
        // отдельно доступен отказ от полета
        var crocodileMove = Assert.Single(moves, m => m.To == new TilePosition(2, 1) && m.WithAirplaneStay == false);
        Assert.Equal(new TilePosition(2, 1), crocodileMove.From);
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 1) && m.WithAirplaneStay).WithAirplaneStay);

        // Act - перелетаем на крокодила
        game.Turn(moves.IndexOf(crocodileMove));
        
        // Assert - пират на месте, самолет израсходован
        var pirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 1), pirate.Position);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenArrowToAirplane_GetAvailableMoves_ReturnSameTileMove()
    {
        // Arrange - рядом с самолетом открытая стрелка, одна из стрелок ведет на клетку самолета
        var map = new FixedMapGenerator(
            new Dictionary<Position, TileParams>
            {
                [new Position(2, 1)] = TileParams.Airplane(),
                [new Position(2, 2)] = TileParams.FourArrowsPerpendicular()
            },
            []
        );
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(2, 2));
        
        // Act - высадка с корабля на самолет
        game.Turn();

        var moves = game.GetAvailableMoves();
        
        // Assert - перелет на стрелку возвращает на ту же клетку,
        // по остальным стрелкам можно улететь дальше
        Assert.Equal(8, moves.Count);
        var returnMove = Assert.Single(moves, m => m.To == new TilePosition(2, 1) && m.WithAirplaneStay == false);
        Assert.Equal(new TilePosition(2, 1), returnMove.From);
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 1) && m.WithAirplaneStay).WithAirplaneStay);
        Assert.Contains(moves, m => m.To == new TilePosition(1, 2) && m.Prev == new Position(2, 2));
        Assert.Contains(moves, m => m.To == new TilePosition(2, 3) && m.Prev == new Position(2, 2));
        Assert.Contains(moves, m => m.To == new TilePosition(3, 2) && m.Prev == new Position(2, 2));

        // Act - перелетаем на стрелку
        game.Turn(moves.IndexOf(returnMove));
        
        // Assert - пират на месте, самолет израсходован
        var pirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 1), pirate.Position);
        Assert.True(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenArrowUpOnCrocodile_Turn_ReturnDeadPirate()
    {
        // Arrange
        var airplaneArrowUpOnCrocodileLineMap = new ThreeTileMapGenerator(
            TileParams.Airplane(),
            TileParams.OneArrowUp(),
            TileParams.Crocodile()
        );
        
        var game = new TestGame(airplaneArrowUpOnCrocodileLineMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        // выбираем ход - вперед на одинарную стрелку перпендикулярно вверх
        game.SetMoveAndTurn(2, 2);
        
        // единственный ход - вперед по стрелке на крокодила
        game.Turn();
        
        // Assert - пират помер
        Assert.Empty(game.Board.AllPirates);
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Single(game.Board.DeadPirates);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void AirplaneThenCrocodileThenArrowUpOnCrocodile_Turn_ReturnDeadPirate()
    {
        // Arrange
        var airplaneArrowUpOnCrocodileLineMap = new ThreeTileMapGenerator(
            TileParams.Airplane(),
            TileParams.OneArrowUp(),
            TileParams.Crocodile()
        );
        
        var game = new TestGame(airplaneArrowUpOnCrocodileLineMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();
        
        // выбираем ход - вперед через клетку на крокодила, крокодил возвращает на самолет
        game.SetMoveAndTurn(2, 3);
        game.SetMoveAndTurn(2, 1);
        
        // выбираем ход - на стрелку перед открытым крокодилом
        game.SetMoveAndTurn(2, 2);
        
        // Assert - пират помер
        Assert.Empty(game.Board.AllPirates);
        Assert.NotNull(game.Board.DeadPirates);
        Assert.Single(game.Board.DeadPirates);
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void OneAirplaneStay_GetAvailableMoves_ReturnIslandTilesWithoutStay()
    {
        // Arrange
        var airplaneOnlyMap = new OneTileMapGenerator(TileParams.Airplane());
        var game = new TestGame(airplaneOnlyMap);
        
        // Act - высадка с корабля на самолет
        game.Turn();

        // остаемся на самолете, отказываемся от полета
        game.SetMoveAndTurn(2, 1);
        
        var moves = game.GetAvailableMoves();
        
        // Assert - следующим ходом доступен только полет, все поле 5 клеток без клетки самолета
        Assert.Equal(4, moves.Count);
        Assert.Equal(new TilePosition(2, 1), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2), 
                new(2, 2),
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.DoesNotContain(moves, m => m.WithAirplaneStay);
        Assert.False(game.Board.Map[2, 1].Used);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void OneAirplaneStayThenNextPirateEnters_GetAvailableMoves_ReturnIslandTilesAndStay()
    {
        // Arrange
        const int piratesPerPlayer = 2;
        var airplaneOnlyMap = new OneTileMapGenerator(TileParams.Airplane());
        var game = new TestGame(airplaneOnlyMap, 5, piratesPerPlayer);
        
        // Act - высадка с корабля на самолет
        game.Turn();

        // первый пират остается на самолете
        game.SetMoveAndTurn(2, 1);

        // ходим вторым пиратом с корабля на самолет - он тоже может улететь или остаться
        game.SetMoveAndTurn(new TilePosition(2, 0), new TilePosition(2, 1));
        
        var moves = game.GetAvailableMoves();
        
        // Assert - второй пират в тот же ход может улететь или остаться: все поле 5 клеток
        Assert.Equal(1, game.TurnNumber);
        Assert.Equal(5, moves.Count);
        Assert.Equal(new TilePosition(2, 1), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2), 
                new(2, 2),
                new(2, 3),
                new(3, 2),
                new(2, 1) // остаться на клетке самолета
            },
            moves.Select(m => m.To)
        );
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 1)).WithAirplaneStay);
        Assert.False(game.Board.Map[2, 1].Used);
    }

    [Fact]
    public void OneAirplaneOpenedWithoutHero_GetAvailableMoves_ReturnIslandTilesAndStay()
    {
        // Arrange - клетка самолета открыта без захода героя, например с маяка
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Airplane());
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(2, 1));

        // Act - высадка с корабля на открытый самолет
        game.Turn();

        var moves = game.GetAvailableMoves();

        // Assert - в тот же ход доступны перелеты и отказ от полета
        Assert.Equal(0, game.TurnNumber);
        Assert.Equal(5, moves.Count);
        Assert.Equal(new TilePosition(2, 1), moves.First().From);
        Assert.Equivalent(new List<TilePosition>
            {
                new(1, 2),
                new(2, 1), // остаться на клетке самолета
                new(2, 2),
                new(2, 3),
                new(3, 2)
            },
            moves.Select(m => m.To)
        );
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 1)).WithAirplaneStay);
    }

    [Fact]
    public void AirplaneWithCoin_GetAvailableMoves_ReturnCoinMoveToOpenTileOnly()
    {
        // Arrange - на клетке самолета монета, одна из клеток острова открыта
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Airplane());
        var game = new TestGame(map);

        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddCoin(new TilePosition(2, 1));

        var moves = game.GetAvailableMoves();
        
        // Assert - с монетой можно перелететь только на открытую клетку
        Assert.Contains(moves, m => m.To == new TilePosition(2, 2) && m.WithCoin);
        Assert.DoesNotContain(moves, m => m.To == new TilePosition(2, 3) && m.WithCoin);
        Assert.False(Assert.Single(moves, m => m.WithAirplaneStay).WithCoin);

        // Act - перелетаем с монетой на открытую клетку
        game.SetMoveAndTurn(2, 2, withCoin: true);
        
        // Assert - монета перенесена
        Assert.Equal(0, game.Board.Map[2, 1].Coins);
        Assert.Equal(1, game.Board.Map[2, 2].Coins);
    }

    [Fact]
    public void AirplaneThenHorse_GetAvailableMoves_ReturnOwnShipByHorseOnly()
    {
        // Arrange - на клетку впереди можно попасть только конем, чужой корабль стоит напротив
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Airplane());
        map.SetTile(new Position(3, 2), TileParams.Horse());
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(3, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));

        // Act
        game.Turn();
        var moves = game.GetAvailableMoves();
        
        // Assert - на свой корабль можно попасть только через коня, на чужой конь не прыгает
        Assert.Equal(5, moves.Count);
        Assert.Contains(moves, m => m.To == new TilePosition(2, 0));
        Assert.DoesNotContain(moves, m => m.To == new TilePosition(2, 4));
        Assert.True(Assert.Single(moves, m => m.To == new TilePosition(2, 0)).Prev == null);

        // Act - прыгаем конем на свой корабль
        game.SetMoveAndTurn(2, 0);
        
        // Assert - пират на корабле, самолет израсходован
        var pirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 0), pirate.Position);
        Assert.True(game.Board.Map[2, 1].Used);
    }

    [Fact]
    public void AirplaneThenArrowToWater_GetAvailableMoves_ReturnWaterAndEnemyShipByArrow()
    {
        // Arrange - за стрелкой вода и чужой корабль
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Airplane());
        map.SetTile(new Position(2, 3), TileParams.FourArrowsPerpendicular());
        var game = new TestGame(map);
        game.Board.OpenTile(new Position(2, 3));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));

        // Act
        game.Turn();
        var moves = game.GetAvailableMoves();
        
        // Assert - в воду и на чужой корабль можно попасть только по стрелке,
        // прямого перелета на корабль нет
        Assert.Contains(moves, m => m.To == new TilePosition(1, 3));
        Assert.Contains(moves, m => m.To == new TilePosition(3, 3));
        Assert.Contains(moves, m => m.To == new TilePosition(2, 4));
        Assert.DoesNotContain(moves, m => m.To == new TilePosition(2, 0));
    }
}

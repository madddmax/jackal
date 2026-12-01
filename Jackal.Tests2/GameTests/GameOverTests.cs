using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.GameTests;

public class GameOverTests
{
    [Fact]
    public void OnePlayerHole_MoveIntoTheHole_ReturnGameOverByAllPiratesEnd()
    {
        // Arrange
        var holeOnlyMap = new OneTileMapGenerator(
            TileParams.Hole()
        );
        var game = new TestGame(holeOnlyMap);
        
        // Act - высадка с корабля на дыру
        game.Turn();
        
        // Assert - все пираты (один) застряли в дыре, карта не открыта = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём конца всех пиратов!", game.GameMessage);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void OnePlayerLighthouse_TurnSearchAllMap_ReturnGameOverByMapExploration()
    {
        // Arrange
        var lighthouseSpinningLineMap = new TwoTileMapGenerator(
            TileParams.Lighthouse(), 
            TileParams.SpinningForest()
        );
        var game = new TestGame(lighthouseSpinningLineMap);
        
        // Act - высадка с корабля на маяк
        game.Turn();
        
        // по очереди смотрим маяком неизвестные клетки
        game.Turn();
        game.Turn();
        game.Turn();
        game.Turn();
        
        // Assert - один игрок, вся карта открыта, золота нет = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём исследования карты!", game.GameMessage);
        Assert.Equal(1, game.TurnNumber);
    }
    
    [Fact]
    public void OnePlayerCoin1_MoveAllCoinsToTheShip_ReturnNoGameOver()
    {
        // Arrange
        var totalCoins = 1;
        var coin1EmptyLineMap = new TwoTileMapGenerator(
            TileParams.Coin(), 
            TileParams.Empty(),
            totalCoins
        );
        var game = new TestGame(coin1EmptyLineMap);
        
        // Act - высадка с корабля на сундук с одной монетой
        game.Turn();
        
        // переносим монету на корабль
        game.SetMoveAndTurn(2, 0, true);
        
        // Assert - один игрок, карта не открыта, перенесли большую часть золота (всё золото) <> конец игры
        Assert.False(game.IsGameOver);
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void TwoPlayersCoin1_MoveAllCoinsToTheShip_ReturnGameOverByGoldDomination()
    {
        // Arrange
        var totalCoins = 1;
        var coin1EmptyLineMap = new TwoTileMapGenerator(
            TileParams.Coin(), 
            TileParams.Empty(),
            totalCoins
        );
        var game = new TestGame(coin1EmptyLineMap);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        
        // Act - высадка с корабля на сундук с одной монетой
        game.Turn();
        
        // переносим монету на корабль
        game.SetMoveAndTurn(2, 0, true);
        
        // Assert - два игрока, карта не открыта, перенесли большую часть золота (всё золото) = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём доминирования по золоту!", game.GameMessage);
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void TwoPlayersCoin1_EqualAmountOfCoinsNoCoinsOnMap_ReturnGameOver()
    {
        // Arrange
        var totalCoins = 2;
        var enemyTeamCoins = 1;
        var coin1LighthouseLineMap = new TwoTileMapGenerator(
            TileParams.Coin(), 
            TileParams.Lighthouse(),
            totalCoins
        );
        var game = new TestGame(coin1LighthouseLineMap);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4), enemyTeamCoins);
        
        // Act - высадка с корабля на сундук с одной монетой
        game.Turn();
        
        // переносим монету на корабль
        game.SetMoveAndTurn(2, 0, true);
        
        // Assert - два игрока, карта не открыта, золота нет на карте, перенесли равные части золота = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа дружбы путём доминирования по золоту!", game.GameMessage);
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void TwoPlayersCoin2_OneCoinMoveToTheShipOneCoinLost_ReturnGameOverByGoldDomination()
    {
        // Arrange
        var totalCoins = 2;
        var coin1EmptyLineMap = new TwoTileMapGenerator(
            TileParams.Coin(2), 
            TileParams.FourArrowsDiagonal(),
            totalCoins
        );
        var game = new TestGame(coin1EmptyLineMap);
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        
        // Act - высадка с корабля на сундук с двумя монетами
        game.Turn();

        // открываем четыре стрелки по диагонали на все углы
        game.SetMoveAndTurn(2, 2);
        
        // прыгаем в воду по стрелке рядом со своим кораблем
        game.SetMoveAndTurn(1, 1);
        
        // залезаем из воды на свой корабль
        game.SetMoveAndTurn(2, 0);
        
        // высадка с корабля на сундук с двумя монетами
        game.Turn();
        
        // переносим монету на корабль
        game.SetMoveAndTurn(2, 0, true);
        
        // высадка с корабля на сундук с двумя монетами
        game.Turn();
        
        // топим вторую монету по стрелке рядом со своим кораблем
        game.SetMoveAndTurn(1, 1, true);
        
        // Assert - два игрока, карта не открыта, перенесли большую часть золота = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём доминирования по золоту!", game.GameMessage);
        Assert.Equal(7, game.TurnNumber);
    }

    [Fact]
    public void OnePlayerCoinOnCannibalNoFridayTile_AllTilesOpen_ReturnGameOverByMapExploration()
    {
        // Arrange - людоед на карте, клетки Пятницы нет
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Cannibal(),
            TileParams.Empty()
        ));
        game.Turn();

        // Act - открываем всю карту, монета остается лежать на людоеде
        game.Board.ShowUnknownTiles();
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - один игрок, вся карта открыта, золото на людоеде недоступно = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём исследования карты!", game.GameMessage);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OnePlayerCoinOnCannibalFridayAlive_AllTilesOpen_ReturnNoGameOver()
    {
        // Arrange - людоед на карте, живой Пятница стоит у людоеда
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Cannibal(),
            TileParams.Friday()
        ));
        game.Turn();

        // Act - открываем всю карту, монета остается лежать на людоеде у Пятницы
        game.Board.ShowUnknownTiles();
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - один игрок, золото на людоеде может забрать живой Пятница <> конец игры
        Assert.False(game.IsGameOver);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OnePlayerCoinOnCannibalFridayDead_AllTilesOpen_ReturnGameOverByMapExploration()
    {
        // Arrange - людоед на карте, Пятница погиб
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Cannibal(),
            TileParams.Friday()
        ));
        game.Turn();

        // Act - открываем всю карту, Пятница погибает, монета остается лежать на людоеде
        game.Board.ShowUnknownTiles();
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.KillPirate(friday);
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - один игрок, вся карта открыта, золото на людоеде недоступно = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём исследования карты!", game.GameMessage);
        Assert.Equal(2, game.TurnNumber);
    }

    [Fact]
    public void OnePlayerCoinOnCannibalFridayGivenRum_AllTilesOpen_ReturnGameOverByMapExploration()
    {
        // Arrange - людоед на карте, живой Пятница стоит у людоеда, у команды бутылка
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Cannibal(),
            TileParams.Friday()
        ));
        game.Turn();

        // Act - открываем всю карту, монета остается лежать на людоеде у Пятницы
        game.Board.ShowUnknownTiles();
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.AddCoin(new TilePosition(2, 2));
        game.Board.Teams[0].RumBottles = 1;

        // Assert - пока Пятница жива, золото на людоеде может забрать <> конца игры нет
        Assert.False(game.IsGameOver);

        // Act - тратим бутылку на Пятнице, монета остается лежать на людоеде
        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        game.Turn(moves.IndexOf(rumMove));

        // Assert - один игрок, вся карта открыта, золото на людоеде недоступно = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём исследования карты!", game.GameMessage);
    }

    [Fact]
    public void TwoPlayersCoinOnCannibalNoFridayTile_ReturnGameOverByGoldDomination()
    {
        // Arrange - людоед на карте, клетки Пятницы нет
        var totalCoins = 1;
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(),
            TileParams.Cannibal(),
            TileParams.Empty(),
            totalCoins
        ));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 4));
        game.Turn();

        // Act - монета остается лежать на людоеде, забрать её некому
        game.Board.ShowUnknownTiles();
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - два игрока, недоступное золото на людоеде не считаем = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа дружбы путём доминирования по золоту!", game.GameMessage);
        Assert.Equal(2, game.TurnNumber);
    }
}
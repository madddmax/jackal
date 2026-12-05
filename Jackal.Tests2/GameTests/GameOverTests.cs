using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;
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
        game.Board.Map[new Position(2, 3)].Used = true; // Пятница появился с клетки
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
        game.Board.Map[new Position(2, 3)].Used = true; // Пятница появился с клетки
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.AddCoin(new TilePosition(2, 2));
        game.Board.Teams[0].RumBottles = 1;

        // Assert - пока Пятница жив, золото на людоеде может забрать <> конца игры нет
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

    [Fact]
    public void OneOfTwoFridaysKilled_CoinOnCannibal_AllTilesOpen_ReturnNoGameOver()
    {
        // Arrange - людоед на карте, у него стояли две Пятницы, один из них погиб
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Cannibal());
        var game = new TestGame(map);
        game.Turn();
        game.Board.OpenTile(new Position(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        game.AddOwnTeamPirate(new TilePosition(2, 2), PirateType.Friday);
        var fridays = game.Board.Teams[0].Pirates.Where(p => p.Type == PirateType.Friday).ToList();
        game.KillPirate(fridays[0]);

        // Act - открываем всю карту, монета остается лежать на людоеде у живого Пятницы
        game.Board.ShowUnknownTiles();
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - один Пятница жив, золото на людоеде может забрать <> конца игры нет
        Assert.False(game.IsGameOver);

        // Act - погибает и второй Пятница, клетки Пятницы на карте нет
        game.KillPirate(fridays[1]);
        game.SetMoveAndTurn(2, 1);

        // Assert - золото на людоеде недоступно = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём исследования карты!", game.GameMessage);
    }

    [Fact]
    public void FridayDeadAnotherFridayTileNotUsed_CoinOnCannibal_AllTilesOpen_ReturnNoGameOver()
    {
        // Arrange - людоед на карте, Пятница погиб, клетка другой Пятницы ещё не использована
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(1, 2), TileParams.Friday());
        map.SetTile(new Position(2, 2), TileParams.Cannibal());
        map.SetTile(new Position(3, 2), TileParams.Friday());
        var game = new TestGame(map);
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.AddOwnTeamPirate(new TilePosition(1, 2), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Map[new Position(1, 2)].Used = true; // Пятница появился с клетки
        game.KillPirate(friday);

        // Act - открываем всю карту, монета остается лежать на людоеде
        game.Board.ShowUnknownTiles();
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - с неиспользованной клетки может появиться новый Пятница <> конца игры нет
        Assert.Equal(TileType.Friday, game.Board.Map[new Position(3, 2)].Type);
        Assert.False(game.IsGameOver);
    }

    [Fact]
    public void FridayTileBoughtOver_NoFridayTileLeft_CoinOnCannibal_ReturnGameOverByMapExploration()
    {
        // Arrange - людоед на карте, Пятница погиб, в колоде пустая клетка
        var map = new FixedMapGenerator([], [TileParams.Empty()]);
        map.SetTile(new Position(1, 2), TileParams.Friday());
        map.SetTile(new Position(2, 2), TileParams.Cannibal());
        var game = new TestGame(map);
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.AddOwnTeamPirate(new TilePosition(1, 2), PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.Board.Map[new Position(1, 2)].Used = true; // Пятница появился с клетки
        game.KillPirate(friday);
        game.Board.Teams[0].Coins = 1;

        // Act - покупаем использованную клетку Пятницы, на её место из колоды приходит пустая клетка
        game.BuyTileAndTurn(1, 2);

        // Assert - клетка Пятницы ушла с карты
        Assert.Equal(TileType.Unknown, game.Board.Map[new Position(1, 2)].Type);

        // Act - открываем всю карту, монета остается лежать на людоеде
        game.Board.ShowUnknownTiles();
        Assert.Equal(TileType.Empty, game.Board.Map[new Position(1, 2)].Type);
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - Пятницы и клетки Пятницы на карте нет - золото на людоеде недоступно = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа HumanPlayer путём исследования карты!", game.GameMessage);
    }

    [Fact]
    public void FridayTileFromDeckAfterBuy_NoActiveFriday_CoinOnCannibal_ReturnNoGameOver()
    {
        // Arrange - людоед на карте, клетки Пятницы нет, в колоде осталась клетка Пятницы
        var map = new FixedMapGenerator([], [TileParams.Friday()]);
        map.SetTile(new Position(2, 2), TileParams.Cannibal());
        var game = new TestGame(map);
        game.Turn();
        game.Board.OpenTile(new Position(1, 2));
        game.Board.Teams[0].Coins = 1;

        // Act - покупаем пустую клетку, из колоды приходит закрытая клетка Пятницы
        game.BuyTileAndTurn(1, 2);
        game.Board.ShowUnknownTiles();
        game.AddCoin(new TilePosition(2, 2));
        game.SetMoveAndTurn(2, 0);

        // Assert - на карте есть неиспользованная клетка Пятницы <> конца игры нет
        Assert.Equal(TileType.Friday, game.Board.Map[new Position(1, 2)].Type);
        Assert.False(game.IsGameOver);
    }

    [Fact]
    public void TwoPlayersSingleHole_AllPiratesInHole_ReturnGameOverByAllPiratesEnd()
    {
        // Arrange - пещера в центре, у первой команды есть бутылка рома
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Hole());
        var game = CreateTwoPlayersGame(map);
        game.Board.Teams[0].RumBottles = 1;

        // Act - высадка обеих команд с кораблей
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 3);

        // первый пират заходит в пещеру и застревает
        game.SetMoveAndTurn(2, 2);

        var isGameOverAfterFirstPirate = game.IsGameOver;

        // второй пират заходит в ту же пещеру
        game.SetMoveAndTurn(2, 2);

        // Assert - пока в пещере не все пираты, конца игры нет
        Assert.False(isGameOverAfterFirstPirate);

        // все пираты застряли в единственной открытой пещере = конец игры, ром из пещеры не помогает
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа дружбы путём конца всех пиратов!", game.GameMessage);
        Assert.Equal(4, game.TurnNumber);
        Assert.All(game.Board.AllPirates, pirate => Assert.True(pirate.IsInHole));
    }
    
    [Fact]
    public void TwoPlayersSingleHole_OwnPirateInHole_TurnIsPassedToAnotherPlayer_ReturnNoGameOver()
    {
        // Arrange - пещера в центре
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Hole());
        var game = CreateTwoPlayersGame(map);

        // Act - высадка обеих команд, первый пират застревает в пещере
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 3);
        game.SetMoveAndTurn(2, 2);

        // второй пират уходит в сторону
        game.SetMoveAndTurn(1, 2);

        // ход первой команды без доступных ходов пропускается
        var ownTeamMoves = game.GetAvailableMoves();
        game.Turn();
        var turnNumberAfterSkip = game.TurnNumber;
        var currentPlayerIndexAfterSkip = game.CurrentPlayerIndex;

        // второй пират ходит снова
        game.SetMoveAndTurn(2, 1);

        // Assert - конца игры нет, очередь перешла ко второму игроку и вернулась к первому,
        // пират первой команды остался в пещере
        Assert.Empty(ownTeamMoves);
        Assert.False(game.IsGameOver);
        Assert.Equal(5, turnNumberAfterSkip);
        Assert.Equal(1, currentPlayerIndexAfterSkip);
        Assert.Equal(6, game.TurnNumber);
        Assert.Equal(0, game.CurrentPlayerIndex);
        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), ownPirate.Position);
        Assert.True(ownPirate.IsInHole);
    }
    
    [Fact]
    public void TwoPlayersNoMoves_FourTurnsWithoutMoves_ReturnGameOverByNoMoves()
    {
        // Arrange - у каждой команды один пират на открытой клетке, все соседи которой вода:
        // ходов нет, но никто не застрял в пещере или ловушке
        const int mapSize = 7;
        var map = new FixedMapGenerator([], []);
        IPlayer[] players = [new HumanPlayer(1, "First player"), new HumanPlayer(2, "Second player")];
        var game = new Game(new GameRequest(mapSize, map, players));

        // убираем пиратов с кораблей
        foreach (var pirate in game.Board.AllPirates)
        {
            game.KillPirate(pirate);
        }

        // полоса воды y=2..4 с двумя отрезанными водой клетками (2,3) и (4,3)
        for (var x = 1; x <= mapSize - 2; x++)
        {
            for (var y = 2; y <= 4; y++)
            {
                var position = new Position(x, y);
                if (y != 3 || x % 2 == 1)
                {
                    map.SetTile(position, TileParams.Water(x, y));
                }

                game.Board.OpenTile(position);
            }
        }

        // по одному пирату на отрезанные клетки
        game.AddPirate(0, new TilePosition(2, 3), PirateType.Usual);
        game.AddPirate(1, new TilePosition(4, 3), PirateType.Usual);

        // Act - три хода подряд ни одна команда не может походить
        for (var turn = 0; turn < 3; turn++)
        {
            game.Turn();
        }

        var isGameOverAfterThreeTurns = game.IsGameOver;

        // четвертый ход подряд без ходов - два полных круга
        game.Turn();

        // Assert - полтора круга без ходов - конца игры еще нет
        Assert.False(isGameOverAfterThreeTurns);
        Assert.All(game.Board.AllPirates, pirate => Assert.False(pirate.IsDisable));

        // два полных круга без ходов = конец игры
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа дружбы путём отсутствия ходов!", game.GameMessage);
        Assert.Equal(4, game.TurnNumber);
    }
    
    [Fact]
    public void TwoPlayersHoleAndRumBarrel_OneRoundWithoutMoves_ReturnNoGameOver()
    {
        // Arrange - пещера в центре, бочка с ромом на месте высадки второй команды
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 2), TileParams.Hole());
        map.SetTile(new Position(2, 3), TileParams.RumBarrel());
        var game = CreateTwoPlayersGame(map);

        // Act - высадка обеих команд, второй пират напился
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 3);

        // первый пират застревает в пещере
        game.SetMoveAndTurn(2, 2);

        // вторая команда пропускает ход - пират пьян, затем первая - пират в пещере
        game.Turn();
        game.Turn();

        // Assert - один полный круг без ходов - конца игры нет, второй пират протрезвел и может ходить
        Assert.False(game.IsGameOver);
        Assert.Equal(5, game.TurnNumber);
        var moves = game.GetAvailableMoves();
        Assert.NotEmpty(moves);
        Assert.All(moves, move => Assert.False(move.WithRumBottle));
    }
    
    [Fact]
    public void TwoPlayersAllPiratesInTraps_TeamHasRum_ReturnNoGameOver()
    {
        // Arrange - ловушки на местах высадки обеих команд, у первой команды бутылка рома
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Trap());
        map.SetTile(new Position(2, 3), TileParams.Trap());
        var game = CreateTwoPlayersGame(map);
        game.Board.Teams[0].RumBottles = 1;

        // Act - обе команды высаживаются в ловушки
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 3);

        var isGameOverAfterLanding = game.IsGameOver;
        var allPiratesInTrapsAfterLanding = game.Board.AllPirates.All(pirate => pirate.IsInTrap);
        var movesAfterLanding = game.GetAvailableMoves();

        // первый пират уходит из ловушки за бутылку
        game.SetMoveAndTurn(2, 2);

        // Assert - конца игры нет: первая команда может уйти из ловушки только за бутылку
        Assert.True(allPiratesInTrapsAfterLanding);
        Assert.False(isGameOverAfterLanding);
        Assert.NotEmpty(movesAfterLanding);
        Assert.All(movesAfterLanding, move => Assert.True(move.WithRumBottle));

        // бутылка потрачена, пират свободен
        Assert.False(game.IsGameOver);
        var ownPirate = game.Board.Teams[0].Pirates.Single();
        Assert.Equal(new TilePosition(2, 2), ownPirate.Position);
        Assert.False(ownPirate.IsInTrap);
        Assert.Equal(0, game.Board.Teams[0].RumBottles);
        Assert.Equal(3, game.TurnNumber);
    }
    
    [Fact]
    public void TwoPlayersAllPiratesInTraps_NoRum_ReturnGameOverByAllPiratesEnd()
    {
        // Arrange - ловушки на местах высадки обеих команд, рома ни у кого нет
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(2, 1), TileParams.Trap());
        map.SetTile(new Position(2, 3), TileParams.Trap());
        var game = CreateTwoPlayersGame(map);

        // Act - обе команды высаживаются в ловушки
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 3);

        // Assert - все пираты застряли в ловушках, уйти некуда = конец игры
        Assert.All(game.Board.AllPirates, pirate => Assert.True(pirate.IsInTrap));
        Assert.True(game.IsGameOver);
        Assert.Equal("Победа дружбы путём конца всех пиратов!", game.GameMessage);
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void ImbalancePack_BotsPlayFullGame_GameIsOver()
    {
        // Arrange - партия ботов на несбалансированном наборе, на карте по несколько Пятниц и миссионеров
        const int mapSize = 9;
        var mapId = Enumerable.Range(1, 50)
            .First(id => CountHeroTiles(new RandomMapGenerator(id, mapSize, TilesPackFactory.Imbalance), mapSize) >= 2);
        var map = new RandomMapGenerator(mapId, mapSize, TilesPackFactory.Imbalance);

        IPlayer[] players = [new VeryEasyPlayer(), new VeryEasyPlayer()];
        var game = new Game(new GameRequest(mapSize, map, players));

        // Act - боты играют до конца партии
        for (var turn = 0; turn < 2000 && game.IsGameOver == false; turn++)
        {
            game.Turn();
        }

        // Assert - партия доиграна до конца, без исключений при нескольких героях на карте
        Assert.True(game.IsGameOver);
    }

    /// <summary>
    /// Число клеток Пятницы и миссионера на карте
    /// </summary>
    private static int CountHeroTiles(IMapGenerator map, int mapSize)
    {
        var count = 0;
        for (var x = 1; x <= mapSize - 2; x++)
        {
            for (var y = 1; y <= mapSize - 2; y++)
            {
                var position = new Position(x, y);
                if (Utils.InCorners(position, 1, mapSize - 2))
                    continue;
                if (map.GetNext(position).Type is TileType.Friday or TileType.Missioner)
                    count++;
            }
        }
        return count;
    }

    /// <summary>
    /// Игра двух игроков, по одному пирату в команде
    /// </summary>
    private static TestGame CreateTwoPlayersGame(IMapGenerator map) =>
        new(map, players: [new HumanPlayer(1, "First player"), new HumanPlayer(2, "Second player")]);
}
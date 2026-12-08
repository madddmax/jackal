using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class BuyTileTests
{
    [Fact]
    public void BuyTile_Turn_ReplacesOpenTileWithUnknownAndDeductsCoin()
    {
        // Arrange - открытая пустая клетка, монета на счету и клетка в колоде
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.Teams[0].Coins = 1;

        var moves = game.GetAvailableMoves();
        Assert.Contains(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 1));

        // Act - покупаем клетку
        game.BuyTileAndTurn(2, 1);

        // Assert - клетка заменена закрытой, монета списана,
        // ход потрачен и очередь ушла дальше
        Assert.Equal(TileType.Unknown, game.Board.Map[new Position(2, 1)].Type);
        Assert.Equal(0, game.Board.Teams[0].Coins);
        Assert.True(game.Board.Teams[0].BuyTileUsed);
        Assert.Equal(1, game.TurnNumber);
        Assert.False(game.Board.Generator.HasUnassignedTiles);
    }

    [Fact]
    public void BuyTile_Turn_BoughtTileOpensLaterWithTileFromDeck()
    {
        // Arrange - купили клетку, в колоде остался сундук с 5 монетами
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.Teams[0].Coins = 1;
        game.BuyTileAndTurn(2, 1);

        // Act - пират открывает купленную закрытую клетку
        game.SetMoveAndTurn(2, 1);

        // Assert - на клетке сундук из колоды,
        // золото колоды учтено в общем золоте карты
        var boughtTile = game.Board.Map[new Position(2, 1)];
        Assert.Equal(TileType.Coin, boughtTile.Type);
        Assert.Equal(5, boughtTile.Coins);
        Assert.Equal(6, game.Board.Generator.TotalCoins);
    }

    [Fact]
    public void BuyTile_SecondAttempt_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - покупка уже была, монету команде вернули
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.Teams[0].Coins = 1;
        game.BuyTileAndTurn(2, 1);
        game.Board.Teams[0].Coins = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - одной команде за игру покупка доступна только один раз,
        // при этом обычные ходы остались
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
        Assert.Contains(moves, m => m.WithBuyTile == false);
    }

    [Fact]
    public void TwoPlayersInTeamMode_FirstPairBought_SecondPairCanBuyTile()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники, команды 1 и 3 союзники
        var game = CreateFourTeamsGame(
            GameModeType.TwoPlayersInTeam, [TileParams.Coin(5), TileParams.Coin(5)]
        );

        // Act - первая пара союзников покупает клетку
        BuyTile(game, 1, 1);

        // Assert - монета списана у обеих команд пары, флаг покупки поставлен обеим,
        // у второй пары монеты остались и покупать ей ещё можно
        Assert.Equal(0, game.Board.Teams[0].Coins);
        Assert.Equal(0, game.Board.Teams[2].Coins);
        Assert.True(game.Board.Teams[0].BuyTileUsed);
        Assert.True(game.Board.Teams[2].BuyTileUsed);
        Assert.Equal(1, game.Board.Teams[1].Coins);
        Assert.Equal(1, game.Board.Teams[3].Coins);
        Assert.False(game.Board.Teams[1].BuyTileUsed);
        Assert.False(game.Board.Teams[3].BuyTileUsed);
        Assert.Equal(TileType.Unknown, game.Board.Map[new Position(1, 1)].Type);

        // Act - ход второй пары: команда 1 покупает клетку
        Assert.Equal(1, game.CurrentTeamId);
        Assert.Contains(game.GetAvailableMoves(), m => m.WithBuyTile && m.To == new TilePosition(3, 3));
        BuyTile(game, 3, 3);

        // Assert - вторая пара тоже смогла купить клетку за монету
        Assert.Equal(TileType.Unknown, game.Board.Map[new Position(3, 3)].Type);
        Assert.Equal(0, game.Board.Teams[1].Coins);
        Assert.Equal(0, game.Board.Teams[3].Coins);
        Assert.True(game.Board.Teams[1].BuyTileUsed);
        Assert.True(game.Board.Teams[3].BuyTileUsed);
        Assert.Equal(2, game.BuyTileTurnCount);
    }

    [Fact]
    public void TwoPlayersInTeamMode_AllyBought_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - игра 2х2, команды 0 и 2 союзники, команда 0 уже покупала клетку
        var game = CreateFourTeamsGame(
            GameModeType.TwoPlayersInTeam, [TileParams.Coin(5), TileParams.Coin(5)]
        );
        BuyTile(game, 1, 1);

        // Act - вторая пара сходила, очередь дошла до союзника - команды 2,
        // у пары снова есть монета, свободная клетка на карте и клетка в колоде
        game.Turn();
        Assert.Equal(2, game.CurrentTeamId);
        game.Board.Teams[0].Coins = 1;
        game.Board.Teams[2].Coins = 1;
        Assert.True(game.Board.Generator.HasUnassignedTiles);
        Assert.Empty(game.Board.Map[new Position(3, 3)].Pirates);
        var moves = game.GetAvailableMoves();

        // Assert - одной паре союзников покупка доступна только один раз,
        // при этом обычные ходы остались
        Assert.Contains(moves, m => m.WithBuyTile == false);
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }

    [Fact]
    public void FourPlayersFreeForAllMode_TwoTeamsBought_ThirdTeamGetsNoBuyTileMoves()
    {
        // Arrange - четыре команды без союзников, две из них уже купили клетки
        var game = CreateFourTeamsGame(
            GameModeType.FreeForAll, [TileParams.Coin(5), TileParams.Coin(5), TileParams.Coin(5)]
        );
        BuyTile(game, 1, 1);
        BuyTile(game, 3, 3);

        // Act - ход третьей команды: сама она ещё не покупала,
        // монета, свободная клетка на карте и клетка в колоде у неё есть
        Assert.Equal(2, game.CurrentTeamId);
        Assert.False(game.Board.Teams[2].BuyTileUsed);
        Assert.Equal(1, game.Board.Teams[2].Coins);
        Assert.True(game.Board.Generator.HasUnassignedTiles);
        Assert.Empty(game.Board.Map[new Position(1, 3)].Pirates);
        var moves = game.GetAvailableMoves();

        // Act - то же самое на ходу четвёртой команды
        game.Turn();
        Assert.Equal(3, game.CurrentTeamId);
        Assert.False(game.Board.Teams[3].BuyTileUsed);
        Assert.Equal(1, game.Board.Teams[3].Coins);
        Assert.Empty(game.Board.Map[new Position(3, 1)].Pirates);
        var fourthTeamMoves = game.GetAvailableMoves();

        // Assert - за игру можно купить не больше двух клеток,
        // при этом обычные ходы остались
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
        Assert.Contains(moves, m => m.WithBuyTile == false);
        Assert.DoesNotContain(fourthTeamMoves, m => m.WithBuyTile);
        Assert.Contains(fourthTeamMoves, m => m.WithBuyTile == false);
    }

    [Fact]
    public void NoCoins_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - открытая клетка и клетка в колоде есть, но нет монет на счету
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        game.Board.OpenTile(new Position(2, 1));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }

    [Fact]
    public void NoUnassignedTiles_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - колода пустая, монета на счету есть
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty()));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.Teams[0].Coins = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }

    [Fact]
    public void NoUnknownTiles_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - монета на счету и клетка в колоде есть,
        // на карте открыта одна клетка из пяти
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        game.Board.Teams[0].Coins = 1;
        game.Board.OpenTile(new Position(2, 1));

        // Act - пока на карте остались закрытые клетки
        var movesWithUnknownTiles = game.GetAvailableMoves();

        // Assert - покупка доступна
        Assert.Contains(movesWithUnknownTiles, m => m.WithBuyTile && m.To == new TilePosition(2, 1));

        // Act - открываем все остальные клетки карты
        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(2, 2));
        game.Board.OpenTile(new Position(2, 3));
        game.Board.OpenTile(new Position(3, 2));
        var moves = game.GetAvailableMoves();

        // Assert - если закрытых клеток на карте нет, покупка недоступна,
        // при этом обычные ходы остались
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
        Assert.Contains(moves, m => m.WithBuyTile == false);
    }

    [Fact]
    public void NoOtherMoves_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - единственный пират попал в ловушку, бутылок с ромом нет,
        // других ходов у команды нет
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(), TileParams.Trap(), TileParams.Empty(),
            unassignedTiles: [TileParams.Coin(5)]
        ));
        game.Turn();
        game.SetMoveAndTurn(2, 2);
        game.Board.Teams[0].Coins = 1;

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - покупка доступна только если есть другие ходы
        Assert.DoesNotContain(moves, m => m.WithBuyTile == false);
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }

    [Fact]
    public void SubTurnOnArrow_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - пират в середине составного хода по стрелке
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(), TileParams.OneArrowUp(), TileParams.Empty(),
            unassignedTiles: [TileParams.Coin(5)]
        ));
        game.Board.Teams[0].Coins = 1;
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(new TilePosition(2, 1), new TilePosition(2, 2));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - покупка доступна только в начале хода
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }

    [Fact]
    public void AfterRumOnMissioner_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - миссионер на соседней клетке, у команды монета и бутылка рома
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(), TileParams.Empty(), TileParams.Empty(),
            unassignedTiles: [TileParams.Coin(5)]
        ));
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Missioner);
        game.Board.Teams[0].Coins = 1;
        game.Board.Teams[0].RumBottles = 1;

        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnMissioner);
        game.Turn(moves.IndexOf(rumMove));

        // Act - дополнительный ход после использования рома на миссионере
        var extraMoves = game.GetAvailableMoves();

        // Assert - покупка в дополнительном ходе недоступна,
        // при этом обычные ходы остались
        Assert.Contains(extraMoves, m => m.WithBuyTile == false);
        Assert.DoesNotContain(extraMoves, m => m.WithBuyTile);
    }

    [Fact]
    public void AfterRumOnFriday_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - Пятница на соседней клетке, у команды монета и бутылка рома
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Empty(), TileParams.Empty(), TileParams.Empty(),
            unassignedTiles: [TileParams.Coin(5)]
        ));
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        game.AddOwnTeamPirate(new TilePosition(2, 1), PirateType.Friday);
        game.Board.Teams[0].Coins = 1;
        game.Board.Teams[0].RumBottles = 1;

        var moves = game.GetAvailableMoves();
        var rumMove = moves.Single(m => m.WithRumOnFriday);
        game.Turn(moves.IndexOf(rumMove));

        // Act - дополнительный ход после использования рома на Пятнице
        var extraMoves = game.GetAvailableMoves();

        // Assert - покупка в дополнительном ходе недоступна,
        // при этом обычные ходы остались
        Assert.Contains(extraMoves, m => m.WithBuyTile == false);
        Assert.DoesNotContain(extraMoves, m => m.WithBuyTile);
    }

    [Fact]
    public void CannabisTurn_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - пират открыл хи-хи траву и ходит за другую команду
        var game = new TestGame(new ThreeTileMapGenerator(
            TileParams.Cannabis(), TileParams.Empty(), TileParams.Empty(),
            unassignedTiles: [TileParams.Coin(5)]
        ));
        game.Board.OpenTile(new Position(1, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(1, 2));
        game.Board.Teams[0].Coins = 1;
        game.Turn();

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - во время обработки травы покупка недоступна
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }

    [Fact]
    public void TileWithCoinOrPirate_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - на открытой клетке лежит монета
        var game = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.Teams[0].Coins = 1;
        game.AddCoin(new TilePosition(2, 1));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - клетку с монетой купить нельзя
        Assert.DoesNotContain(moves, m => m.WithBuyTile);

        // Arrange - на открытой клетке стоит чужой пират
        var gameWithPirate = new TestGame(new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]));
        gameWithPirate.Board.OpenTile(new Position(2, 1));
        gameWithPirate.Board.Teams[0].Coins = 1;
        gameWithPirate.AddEnemyTeamAndPirate(new TilePosition(2, 1));

        // Act
        var movesWithPirate = gameWithPirate.GetAvailableMoves();

        // Assert - клетку с пиратом купить нельзя
        Assert.DoesNotContain(movesWithPirate, m => m.WithBuyTile);
    }

    [Fact]
    public void SpinningTileWithCoinOnUpperLevel_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - открыты две клетки леса, на верхнем уровне одной из них лежит монета
        var game = new TestGame(new OneTileMapGenerator(TileParams.SpinningForest(), [TileParams.Coin(5)]));
        game.Board.OpenTile(new Position(2, 1));
        game.Board.OpenTile(new Position(2, 2));
        game.Board.Teams[0].Coins = 1;
        game.AddCoin(new TilePosition(2, 1, 1));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - клетку-вертушку с монетой на верхнем уровне купить нельзя,
        // такую же клетку без монет купить можно
        Assert.DoesNotContain(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 1));
        Assert.Contains(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 2));
    }

    [Fact]
    public void TileOpenedFromLighthouse_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - клетки с ромом, Бен Ганном, Пятницей, миссионером и самолетом,
        // открытые с маяка и ещё не использованные, купить нельзя
        var pendingTiles = new[]
        {
            TileParams.RumBottle(),
            TileParams.BenGunn(),
            TileParams.Friday(),
            TileParams.Missioner(),
            TileParams.Airplane()
        };
        foreach (var pendingTile in pendingTiles)
        {
            var map = new FixedMapGenerator(
                [],
                [TileParams.Coin(5)]
            );
            map.SetTile(new Position(2, 2), pendingTile);

            var game = new TestGame(map);
            game.Board.OpenTile(new Position(2, 2));
            game.Board.Teams[0].Coins = 1;

            // Act
            var moves = game.GetAvailableMoves();

            // Assert
            Assert.DoesNotContain(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 2));
        }

        // а использованную хи-хи траву, открытую с маяка (она срабатывает
        // сразу после окончания всех просмотров и запускает режим травы),
        // после отыгрыша режима купить можно
        var cannabisMap = new FixedMapGenerator(
            [],
            [TileParams.Coin(5)]
        );
        cannabisMap.SetTile(new Position(2, 2), TileParams.Cannabis());

        var gameWithCannabis = new TestGame(cannabisMap);
        gameWithCannabis.Board.OpenTile(new Position(2, 2));
        gameWithCannabis.Board.Map[new Position(2, 2)].Used = true; // трава сработала
        gameWithCannabis.Board.Teams[0].Coins = 1;

        var movesWithCannabis = gameWithCannabis.GetAvailableMoves();
        Assert.Contains(movesWithCannabis, m => m.WithBuyTile && m.To == new TilePosition(2, 2));

        // а использованный самолет, с которого уже улетели, купить можно
        var airplaneMap = new FixedMapGenerator(
            [],
            [TileParams.Coin(5)]
        );
        airplaneMap.SetTile(new Position(2, 2), TileParams.Airplane());

        var gameWithAirplane = new TestGame(airplaneMap);
        gameWithAirplane.Board.OpenTile(new Position(2, 2));
        gameWithAirplane.Board.Map[new Position(2, 2)].Used = true; // с самолета уже улетели
        gameWithAirplane.Board.Teams[0].Coins = 1;

        var movesWithAirplane = gameWithAirplane.GetAvailableMoves();
        Assert.Contains(movesWithAirplane, m => m.WithBuyTile && m.To == new TilePosition(2, 2));
    }

    [Fact]
    public void TwoEmptyOpenHoles_GetAvailableMoves_ReturnBuyTileMovesForHoles()
    {
        // Arrange - на карте ровно две пустые открытые пещеры, монета на счету и клетка в колоде есть
        var game = CreateGameWithTwoOpenHoles();

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - обе пещеры и пустую клетку купить можно, обычные ходы остались
        Assert.Contains(moves, m => m.WithBuyTile && m.To.Position == new Position(1, 2));
        Assert.Contains(moves, m => m.WithBuyTile && m.To.Position == new Position(3, 2));
        Assert.Contains(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 1));
        Assert.Contains(moves, m => m.WithBuyTile == false);
    }

    [Fact]
    public void TwoOpenHolesWithCoinOnOne_GetAvailableMoves_ReturnNoBuyTileMovesForHoles()
    {
        // Arrange - на одной из двух открытых пещер лежит монета
        var game = CreateGameWithTwoOpenHoles();
        game.AddCoin(new TilePosition(3, 2));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - обе пещеры купить нельзя: после покупки оставшаяся с монетой
        // станет единственной открытой пещерой, при этом пустую клетку купить можно
        Assert.DoesNotContain(moves, m => m.WithBuyTile && m.To.Position == new Position(1, 2));
        Assert.DoesNotContain(moves, m => m.WithBuyTile && m.To.Position == new Position(3, 2));
        Assert.Contains(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 1));
    }

    [Fact]
    public void TwoOpenHolesWithPirateOnOne_GetAvailableMoves_ReturnNoBuyTileMovesForHoles()
    {
        // Arrange - на одной из двух открытых пещер стоит чужой пират
        var game = CreateGameWithTwoOpenHoles();
        game.AddEnemyTeamAndPirate(new TilePosition(3, 2));

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - обе пещеры купить нельзя: после покупки оставшаяся с пиратом
        // станет единственной открытой пещерой, при этом пустую клетку купить можно
        Assert.DoesNotContain(moves, m => m.WithBuyTile && m.To.Position == new Position(1, 2));
        Assert.DoesNotContain(moves, m => m.WithBuyTile && m.To.Position == new Position(3, 2));
        Assert.Contains(moves, m => m.WithBuyTile && m.To == new TilePosition(2, 1));
    }

    [Fact]
    public void TwoEmptyOpenHoles_BuyTileAndTurn_ReplacesHoleWithUnknownAndLeavesSingleOpenHole()
    {
        // Arrange - на карте ровно две пустые открытые пещеры
        var game = CreateGameWithTwoOpenHoles();

        // Act - покупаем одну из пещер
        game.BuyTileAndTurn(1, 2);

        // Assert - пещера заменена закрытой клеткой, монета списана,
        // оставшаяся пещера стала единственной открытой
        Assert.Equal(TileType.Unknown, game.Board.Map[new Position(1, 2)].Type);
        Assert.Equal(0, game.Board.Teams[0].Coins);
        Assert.True(game.Board.Teams[0].BuyTileUsed);
        Assert.True(game.Board.IsSingleOpenHole(new Position(3, 2)));
    }

    [Fact]
    public void OneOrThreeOpenHoles_GetAvailableMoves_ReturnBuyTileMovesForHoles()
    {
        // Arrange - запрет действует только при ровно двух открытых пещерах,
        // при одной или трёх пещеры купить можно
        Position[] holePositions = [new Position(1, 2), new Position(3, 2), new Position(2, 2)];
        foreach (var holesCount in new[] { 1, 3 })
        {
            var map = new FixedMapGenerator([], [TileParams.Coin(5)]);
            var game = new TestGame(map);
            game.Board.Teams[0].Coins = 1;
            game.Board.OpenTile(new Position(2, 1));
            foreach (var holePosition in holePositions.Take(holesCount))
            {
                map.SetTile(holePosition, TileParams.Hole());
                game.Board.OpenTile(holePosition);
            }

            // Act
            var moves = game.GetAvailableMoves();

            // Assert
            foreach (var holePosition in holePositions.Take(holesCount))
            {
                Assert.Contains(moves, m => m.WithBuyTile && m.To.Position == holePosition);
            }
        }
    }

    // Игра с ровно двумя пустыми открытыми пещерами в (1,2) и (3,2),
    // монетой на счету команды и клеткой в колоде
    private static TestGame CreateGameWithTwoOpenHoles()
    {
        var map = new FixedMapGenerator([], [TileParams.Coin(5)]);
        map.SetTile(new Position(1, 2), TileParams.Hole());
        map.SetTile(new Position(3, 2), TileParams.Hole());
        var game = new TestGame(map);
        game.Board.Teams[0].Coins = 1;
        game.Board.OpenTile(new Position(2, 1));
        game.Board.OpenTile(new Position(1, 2));
        game.Board.OpenTile(new Position(3, 2));
        return game;
    }

    // Игра 2х2 или на четверых (каждый сам за себя): все команды высадились на берег
    // и очередь у первой команды, у каждой команды по монете,
    // четыре угла острова открыты и свободны
    private static Game CreateFourTeamsGame(GameModeType gameMode, List<TileParams> unassignedTiles)
    {
        IPlayer[] players =
        [
            new HumanPlayer(1, "HumanPlayer1"),
            new HumanPlayer(2, "HumanPlayer2"),
            new HumanPlayer(3, "HumanPlayer3"),
            new HumanPlayer(4, "HumanPlayer4"),
        ];

        // запас золота нужен, чтобы игра не закончилась доминированием по монетам команд
        var map = new ThreeTileMapGenerator(
            TileParams.Empty(), TileParams.Empty(), TileParams.Empty(),
            totalCoins: 10, unassignedTiles: unassignedTiles
        );
        var game = new Game(new GameRequest(5, map, players, gameMode, 1));

        // каждая команда первым ходом высаживается на берег, очередь возвращается к первой команде
        for (var i = 0; i < 4; i++)
        {
            game.Turn();
        }

        game.Board.OpenTile(new Position(1, 1));
        game.Board.OpenTile(new Position(1, 3));
        game.Board.OpenTile(new Position(3, 1));
        game.Board.OpenTile(new Position(3, 3));
        foreach (var team in game.Board.Teams)
        {
            team.Coins = 1;
        }

        return game;
    }

    // Сделать ход покупкой клетки за монету по координатам клетки
    private static void BuyTile(Game game, int x, int y)
    {
        var position = new TilePosition(x, y);
        var moves = game.GetAvailableMoves();
        var moveNum = moves.FindIndex(m => m.To == position && m.WithBuyTile);
        ((IHumanPlayer)game.CurrentPlayer).SetMove(moveNum, null);
        game.Turn();
    }
}

using System.Collections.Generic;
using System.Linq;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class CannabisTests
{
    [Fact]
    public void OneCannabis_GetAvailableMoves_ReturnNearestMoves()
    {
        // Arrange
        var cannabisOnlyMap = new OneTileMapGenerator(TileParams.Cannabis());
        var game = new TestGame(cannabisOnlyMap);

        // Act - высадка с корабля на хи-хи траву
        game.Turn();
        var moves = game.GetAvailableMoves();

        // Assert - доступно 4 хода на соседние клетки с хи-хи травы в месте высадки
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

    /// <summary>
    /// Два живых игрока - режим травы наблюдаем через CurrentPlayerIndex:
    /// пока CannabisTurnCount == 0 ход своей команды выбирает свой игрок,
    /// при активном режиме ход команды выбирает чужой игрок
    /// </summary>
    private static IPlayer[] TwoPlayers() =>
        [new HumanPlayer(1, "PlayerA"), new HumanPlayer(2, "PlayerB")];

    [Fact]
    public void CannabisFoundViaLighthouse_Turn_CannabisStartsAfterAllViews()
    {
        // Arrange - две команды, пират высаживается на маяк, среди просматриваемых клеток трава
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Lighthouse());
        map.SetTile(new Position(3, 2), TileParams.Cannabis());
        var game = new TestGame(map, mapSize: 7, players: TwoPlayers());

        // Act - высадка на маяк, доступно 4 просмотра
        game.SetMoveAndTurn(3, 1);
        Assert.Equal(4, game.SubTurn.LighthouseViewCount);
        Assert.Equal(0, game.SubTurn.CannabisTurnCount);

        // первый просмотр открывает траву - она только запоминается,
        // оставшиеся просмотры по-прежнему выбирает тот же игрок
        game.SetMoveAndTurn(3, 2);
        Assert.Equal(3, game.SubTurn.LighthouseViewCount);
        Assert.Equal(0, game.SubTurn.CannabisTurnCount);
        Assert.Equal(1, game.SubTurn.PendingCannabisCount);
        Assert.True(game.Board.Map[new Position(3, 2)].Used);
        Assert.Equal(game.TurnNumber % 2, game.CurrentPlayerIndex);

        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 2);
        Assert.Equal(1, game.SubTurn.LighthouseViewCount);
        Assert.Equal(0, game.SubTurn.CannabisTurnCount);
        Assert.Equal(game.TurnNumber % 2, game.CurrentPlayerIndex);

        // последний просмотр маяка
        game.SetMoveAndTurn(4, 1);

        // Assert - режим травы включился, каждая команда один раз ходит за чужую (2 команды = 2 хода)
        Assert.Equal(1, game.TurnNumber);
        Assert.Equal(0, game.SubTurn.LighthouseViewCount);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);
        Assert.Equal(0, game.SubTurn.PendingCannabisCount);
        Assert.NotEqual(game.TurnNumber % 2, game.CurrentPlayerIndex);
    }

    [Fact]
    public void CannabisThenLighthouseViaLighthouse_Turn_CannabisStartsAfterNextLighthouseViews()
    {
        // Arrange - маяк, трава и второй маяк среди просматриваемых клеток
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Lighthouse());
        map.SetTile(new Position(3, 2), TileParams.Cannabis());
        map.SetTile(new Position(2, 2), TileParams.Lighthouse());
        var game = new TestGame(map, mapSize: 7, players: TwoPlayers());

        // Act - высадка на маяк, первый просмотр открывает траву
        game.SetMoveAndTurn(3, 1);
        game.SetMoveAndTurn(3, 2);
        Assert.Equal(1, game.SubTurn.PendingCannabisCount);

        // второй просмотр открывает еще один маяк - еще +4 просмотра,
        // режим травы все еще не включен, просмотры выбирает тот же игрок
        game.SetMoveAndTurn(2, 2);
        Assert.Equal(6, game.SubTurn.LighthouseViewCount);
        Assert.Equal(0, game.SubTurn.CannabisTurnCount);
        Assert.Equal(game.TurnNumber % 2, game.CurrentPlayerIndex);

        // просматриваем оставшиеся шесть клеток
        game.SetMoveAndTurn(2, 1);
        Assert.Equal(0, game.SubTurn.CannabisTurnCount);
        game.SetMoveAndTurn(4, 1);
        game.SetMoveAndTurn(1, 2);
        game.SetMoveAndTurn(4, 2);
        game.SetMoveAndTurn(1, 3);
        game.SetMoveAndTurn(4, 3);

        // Assert - режим травы включился только после всех просмотров со второго маяка
        Assert.Equal(1, game.TurnNumber);
        Assert.Equal(0, game.SubTurn.LighthouseViewCount);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);
        Assert.NotEqual(game.TurnNumber % 2, game.CurrentPlayerIndex);
    }

    [Fact]
    public void LighthouseFoundDuringCannabisTurn_Turn_ForeignPlayerChoosesViews()
    {
        // Arrange - первая команда напрямую открывает траву,
        // вторая команда (ходом которой управляет чужой игрок) высаживается на маяк
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Cannabis());
        map.SetTile(new Position(3, 5), TileParams.Lighthouse());
        map.SetTile(new Position(2, 5), TileParams.Cannabis());
        var game = new TestGame(map, mapSize: 7, players: TwoPlayers());

        // Act - прямое открытие травы: режим активен со следующего хода
        game.SetMoveAndTurn(3, 1);
        Assert.Equal(1, game.TurnNumber);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);
        Assert.NotEqual(game.TurnNumber % 2, game.CurrentPlayerIndex);

        // ход второй команды выбирает чужой игрок,
        // он же выбирает и клетки для просмотра с маяка
        game.SetMoveAndTurn(3, 5);
        Assert.Equal(4, game.SubTurn.LighthouseViewCount);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);
        Assert.NotEqual(game.TurnNumber % 2, game.CurrentPlayerIndex);

        // первый просмотр открывает траву - она сработает после окончания всех просмотров
        game.SetMoveAndTurn(2, 5);
        Assert.Equal(3, game.SubTurn.LighthouseViewCount);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);
        Assert.Equal(1, game.SubTurn.PendingCannabisCount);

        game.SetMoveAndTurn(4, 5);
        game.SetMoveAndTurn(2, 4);
        game.SetMoveAndTurn(4, 4);

        // Assert - каждая трава дала по одному ходу за чужую команду на каждую команду
        Assert.Equal(2, game.TurnNumber);
        Assert.Equal(3, game.SubTurn.CannabisTurnCount);
        Assert.Equal(0, game.SubTurn.PendingCannabisCount);
        Assert.NotEqual(game.TurnNumber % 2, game.CurrentPlayerIndex);
    }

    [Fact]
    public void CannabisAsLastLighthouseView_Turn_CannabisStartsNextTurn()
    {
        // Arrange - трава среди просматриваемых клеток, открываем ее последней
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Lighthouse());
        map.SetTile(new Position(2, 3), TileParams.Cannabis());
        var game = new TestGame(map, mapSize: 7, players: TwoPlayers());

        // Act - высадка на маяк и три пустых просмотра
        game.SetMoveAndTurn(3, 1);
        game.SetMoveAndTurn(3, 2);
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 2);
        Assert.Equal(1, game.SubTurn.LighthouseViewCount);
        Assert.Equal(0, game.SubTurn.CannabisTurnCount);

        // последний просмотр открывает траву
        game.SetMoveAndTurn(2, 3);

        // Assert - режим травы включился со следующего хода
        Assert.Equal(1, game.TurnNumber);
        Assert.Equal(0, game.SubTurn.LighthouseViewCount);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);
        Assert.Equal(0, game.SubTurn.PendingCannabisCount);
        Assert.True(game.Board.Map[new Position(2, 3)].Used);
        Assert.NotEqual(game.TurnNumber % 2, game.CurrentPlayerIndex);
    }

    [Fact]
    public void SecondCannabisDirectOpenDuringCannabisTurn_Turn_AddsOneTurnPerTeam()
    {
        // Arrange - две травы: по одной для прямой высадки каждой команды
        var map = new FixedMapGenerator([], []);
        map.SetTile(new Position(3, 1), TileParams.Cannabis());
        map.SetTile(new Position(3, 5), TileParams.Cannabis());
        var game = new TestGame(map, mapSize: 7, players: TwoPlayers());

        // Act - первая команда открывает траву: 2 хода за чужую команду
        game.SetMoveAndTurn(3, 1);
        Assert.Equal(1, game.TurnNumber);
        Assert.Equal(2, game.SubTurn.CannabisTurnCount);

        // во время режима чужой игрок напрямую открывает вторую траву
        game.SetMoveAndTurn(3, 5);

        // Assert - текущий ход расходуется из квоты первой травы,
        // вторая трава добавляет ровно по одному ходу за чужую команду на каждую команду
        Assert.Equal(2, game.TurnNumber);
        Assert.Equal(3, game.SubTurn.CannabisTurnCount);
        Assert.True(game.Board.Map[new Position(3, 5)].Used);
    }

    [Fact]
    public void CannabisFromLighthouseCannabisTurn_GetAvailableMoves_ReturnNoBuyTileMoves()
    {
        // Arrange - трава открыта с маяка, режим травы включился после всех просмотров
        var map = new FixedMapGenerator([], [TileParams.Coin(5)]);
        map.SetTile(new Position(3, 1), TileParams.Lighthouse());
        map.SetTile(new Position(3, 2), TileParams.Cannabis());
        var game = new TestGame(map, mapSize: 7);
        game.Board.Teams[0].Coins = 1;

        game.SetMoveAndTurn(3, 1);
        game.SetMoveAndTurn(3, 2);
        game.SetMoveAndTurn(2, 1);
        game.SetMoveAndTurn(2, 2);
        game.SetMoveAndTurn(4, 1);
        Assert.Equal(1, game.SubTurn.CannabisTurnCount);

        // Act
        var moves = game.GetAvailableMoves();

        // Assert - во время обработки травы, начавшейся с маяка, покупка недоступна
        Assert.DoesNotContain(moves, m => m.WithBuyTile);
    }
}

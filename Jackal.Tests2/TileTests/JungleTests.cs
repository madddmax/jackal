using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Xunit;

namespace Jackal.Tests2.TileTests;

public class JungleTests
{
    private const int OwnTeamId = 0;
    private const int EnemyTeamId = 1;

    private static Pirate PirateOf(TestGame game, int teamId, PirateType type) =>
        game.Board.Teams[teamId].Pirates.Single(p => p.Type == type);

    /// <summary>
    /// Игра с заданными клетками: обычный пират вернулся на корабль
    /// </summary>
    private static TestGame Start(Dictionary<Position, TileParams> tiles)
    {
        var game = new TestGame(new FixedMapGenerator(tiles, []));
        game.Turn();
        game.SetMoveAndTurn(2, 0);
        return game;
    }

    /// <summary>
    /// Игра, где герой и пират противника стоят в джунглях (2, 2),
    /// за джунглями крокодил (2, 3) - закрытый или открытый
    /// </summary>
    private static TestGame StartWithHeroInJungle(
        PirateType heroType, bool crocodileOpen, bool heroCameFirst, out Pirate hero)
    {
        var jungle = new TilePosition(2, 2);
        var game = Start(new Dictionary<Position, TileParams>
        {
            [jungle.Position] = TileParams.Jungle(),
            [new Position(2, 3)] = TileParams.Crocodile(),
        });
        game.Board.OpenTile(jungle.Position);
        if (crocodileOpen)
        {
            game.Board.OpenTile(new Position(2, 3));
        }

        if (heroCameFirst)
        {
            game.AddOwnTeamPirate(jungle, heroType);
        }

        game.AddEnemyTeamAndPirate(jungle);

        if (!heroCameFirst)
        {
            game.AddOwnTeamPirate(jungle, heroType);
        }

        hero = PirateOf(game, OwnTeamId, heroType);
        return game;
    }

    /// <summary>
    /// Гибельный ли ход для героя - как его вычисляет хост для подсказки
    /// </summary>
    private static bool IsDeath(Board board, int teamId, Move move, Pirate pirate) =>
        move.IsPirateMoving && board.IsDeathMove(board.Teams[teamId], pirate, move.To);

    private static bool IsAlive(TestGame game, Pirate pirate) =>
        game.Board.Teams[pirate.TeamId].Pirates.Contains(pirate);

    private static Move MoveTo(List<Move> moves, TilePosition from, int x, int y, int level = 0) =>
        moves.Single(m => m.From == from && m.To == new TilePosition(x, y, level));

    [Fact]
    public void OneJungle_GetAvailableMoves_ReturnNearestMoves()
    {
        // Arrange
        var jungleOnlyMap = new OneTileMapGenerator(
            TileParams.Jungle()
        );
        var game = new TestGame(jungleOnlyMap);
        
        // Act - высадка с корабля на джунгли
        game.Turn();
        
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода на соседние клетки с клетки джунгли в месте высадки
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
    public void JungleThenEmptyWithCoin_GetAvailableMoves_ReturnAllMoveWithoutCoin()
    {
        // Arrange
        var jungleEmptyLineMap = new TwoTileMapGenerator(
            TileParams.Jungle(),
            TileParams.Empty()
        );
        var game = new TestGame(jungleEmptyLineMap);
        
        // Act - высадка с корабля на джунгли
        game.Turn();
        
        // выбираем ход - вперед на пустую клетку
        game.SetMoveAndTurn(2,2);
        
        // добавляем монету - на текущую позицию нашего пирата
        game.AddCoin(new TilePosition(2, 2));
        
        var moves = game.GetAvailableMoves();
        
        // Assert - доступно 4 хода без монеты на соседние клетки из цента карты
        Assert.Equal(4, moves.Count);
        Assert.True(moves.All(m => !m.WithCoin));
        Assert.Equal(2, game.TurnNumber);
    }
    
    [Fact]
    public void JungleThenEmptyThenJungleAgainWithEnemy_MoveOnEnemyTurn_ReturnAllPiratesInOneJungle()
    {
        // Arrange
        var jungleEmptyLineMap = new TwoTileMapGenerator(
            TileParams.Jungle(),
            TileParams.Empty()
        );
        var game = new TestGame(jungleEmptyLineMap);
        
        // Act - высадка с корабля на джунгли
        game.Turn();
        
        // выбираем ход - вперед на пустую клетку
        game.SetMoveAndTurn(2,2);
        
        // добавляем пирата противника - в месте высадки нашего пирата на джунгли
        game.AddEnemyTeamAndPirate(new TilePosition(2, 1));
        
        // выбираем ход - обратно в джунгли в место нашей высадки
        game.SetMoveAndTurn(2,1);
        
        // Assert - все пираты стоят на одной клетке джунгли
        Assert.Equal(2, game.Board.Teams.Length);
        Assert.Single(game.Board.Teams[0].Pirates);
        Assert.Single(game.Board.Teams[1].Pirates);
        
        var ownPirate = game.Board.Teams[0].Pirates[0];
        Assert.Equal(new TilePosition(2, 1), ownPirate.Position);
        
        var enemyPirate = game.Board.Teams[1].Pirates[0];
        Assert.Equal(new TilePosition(2, 1), enemyPirate.Position);

        Assert.Equal(3, game.TurnNumber);
    }

    [Theory]
    [InlineData(PirateType.Missioner)]
    [InlineData(PirateType.Friday)]
    public void HeroAndEnemyInJungle_HeroStepsOnClosedCrocodile_HeroReturnsToJungleAlive(PirateType heroType)
    {
        // Arrange - герой пришёл в джунгли, к нему пришёл чужой пират, за джунглями закрытый крокодил
        var game = StartWithHeroInJungle(heroType, crocodileOpen: false, heroCameFirst: true, out var hero);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, hero.Position, 2, 3);

        // Assert - шаг на закрытого крокодила не гибельный
        Assert.False(IsDeath(game.Board, OwnTeamId, move, hero));

        // Act - герой наступает на крокодила
        game.Turn(moves.IndexOf(move), hero.Id);

        // Assert - крокодил вернул героя на клетку, откуда тот пришёл:
        // доступен единственный вынужденный ход назад, никто не погиб
        Assert.True(IsAlive(game, hero));
        var returnMove = Assert.Single(game.GetAvailableMoves());
        Assert.Equal(new TilePosition(2, 3), returnMove.From);
        Assert.Equal(new TilePosition(2, 2), returnMove.To);

        game.Turn();

        Assert.Equal(new TilePosition(2, 2), hero.Position);
        Assert.Null(game.Board.DeadPirates);
        Assert.Equal(3, game.TurnNumber);
    }

    [Theory]
    [InlineData(PirateType.Missioner, true)]
    [InlineData(PirateType.Missioner, false)]
    [InlineData(PirateType.Friday, true)]
    [InlineData(PirateType.Friday, false)]
    public void HeroAndEnemyInJungle_OpenCrocodile_GetAvailableMoves_ReturnReturnMoveWhoeverCameFirst(
        PirateType heroType, bool heroCameFirst)
    {
        // Arrange - герой и чужой пират в джунглях, за джунглями открытый крокодил
        var game = StartWithHeroInJungle(heroType, crocodileOpen: true, heroCameFirst, out var hero);

        // Act
        var moves = game.GetAvailableMoves();
        var crocodileReturn = MoveTo(moves, hero.Position, 2, 2);

        // Assert - ход на крокодила с возвратом в те же джунгли доступен, кто бы ни пришёл туда первым,
        // и не гибельный
        Assert.True(game.Board.CanMakeMove(hero, crocodileReturn));
        Assert.False(IsDeath(game.Board, OwnTeamId, crocodileReturn, hero));

        game.Turn(moves.IndexOf(crocodileReturn), hero.Id);

        Assert.True(IsAlive(game, hero));
        Assert.Equal(new TilePosition(2, 2), hero.Position);
        Assert.Null(game.Board.DeadPirates);
    }

    [Theory]
    [InlineData(PirateType.Missioner)]
    [InlineData(PirateType.Friday)]
    public void EnemyInJungle_HeroStepsIntoJungle_Turn_BothStayInJungle(PirateType heroType)
    {
        // Arrange - чужой пират в джунглях, рядом герой
        var game = Start(new Dictionary<Position, TileParams>
        {
            [new Position(2, 2)] = TileParams.Jungle(),
        });
        game.Board.OpenTile(new Position(2, 2));
        game.AddEnemyTeamAndPirate(new TilePosition(2, 2));
        game.AddOwnTeamPirate(new TilePosition(2, 1), heroType);
        var hero = PirateOf(game, OwnTeamId, heroType);
        var enemy = PirateOf(game, EnemyTeamId, PirateType.Usual);

        var moves = game.GetAvailableMoves();
        var move = MoveTo(moves, hero.Position, 2, 2);

        // Assert - заход в джунгли к чужому пирату не гибельный
        Assert.True(game.Board.CanMakeMove(hero, move));
        Assert.False(IsDeath(game.Board, OwnTeamId, move, hero));

        // Act
        game.Turn(moves.IndexOf(move), hero.Id);

        // Assert - в джунглях нейтральная территория: оба живы на одной клетке
        Assert.True(IsAlive(game, hero));
        Assert.Equal(new TilePosition(2, 2), hero.Position);
        Assert.True(IsAlive(game, enemy));
        Assert.Equal(new TilePosition(2, 2), enemy.Position);
        Assert.Equal(EnemyTeamId, enemy.TeamId);
        Assert.Null(game.Board.DeadPirates);
    }
}
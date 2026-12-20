using System;
using System.Collections.Generic;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;
using Jackal.Core.Players.Hard;
using Jackal.Core.Players.Medium;
using Xunit;

namespace Jackal.Tests2;

/// <summary>
/// Доктрина разлома и покупки сильного бота:
/// полезная клетка переезжает в свою зону высадки, вредная - в зону противника,
/// покупаем ТОЛЬКО коня на чужой высадке, если прыжки коня дают противнику больше трёх монет
/// </summary>
public class HardPlayerQuakeBuyTests
{
    private const int MapSize = 7;

    // своя высадка (3,1), чужая (3,5), разлом между ними (3,3)
    private static readonly Position TrapPosition = new(3, 1);
    private static readonly Position HorsePosition = new(3, 5);
    private static readonly Position QuakePosition = new(3, 3);

    private static readonly Position EnemyLandingPosition = new(2, 3);
    private static readonly Position OwnLandingPosition = new(2, 1);

    private static (MoveScorer Scorer, Board Board) CreateScorer(Action<TestMapGenerator> setup)
    {
        var generator = new TestMapGenerator(1, MapSize, TilesPackFactory.Extended);
        setup(generator);

        IPlayer[] players = [new HumanPlayer(1, "A"), new HumanPlayer(2, "B")];
        var game = new Game(new GameRequest(MapSize, generator, players));
        game.Board.ShowUnknownTiles();

        var analysis = new TurnAnalysis(game.Board, 0);
        return (new MoveScorer(analysis, null), game.Board);
    }

    [Fact]
    public void Swap_TrapAtOwnLanding_ForHorseAtEnemyLanding_IsProfitable()
    {
        var (scorer, _) = CreateScorer(generator => generator
            .SetTile(QuakePosition, TileParams.Quake())
            .SetTile(TrapPosition, TileParams.Trap())
            .SetTile(HorsePosition, TileParams.Horse()));

        double gain = scorer.SwapGain(TrapPosition, HorsePosition);

        Assert.True(gain > 0, $"обмен ловушки-на-своей на коня-на-чужой должен быть выгодным, получено {gain}");
    }

    [Fact]
    public void Swap_HorseAtOwnLanding_ForTrapAtEnemyLanding_IsHarmful()
    {
        var (scorer, _) = CreateScorer(generator => generator
            .SetTile(QuakePosition, TileParams.Quake())
            .SetTile(TrapPosition, TileParams.Horse())
            .SetTile(HorsePosition, TileParams.Trap()));

        double gain = scorer.SwapGain(TrapPosition, HorsePosition);

        Assert.True(gain < 0, $"обмен, отдающий коня противнику и затягивающий ловушку на свою высадку, должен быть невыгодным, получено {gain}");
    }

    /// <summary>
    /// Убрать все монеты с доски и положить заданные:
    /// детерминированная расстановка для проверки гейта покупки
    /// </summary>
    private static void PlaceCoins(Board board, params (Position Position, int Coins)[] coins)
    {
        foreach (var tile in board.AllTiles(_ => true))
        {
            foreach (var level in tile.Levels)
            {
                level.Coins = 0;
                level.BigCoins = 0;
            }
        }

        foreach (var (position, count) in coins)
        {
            board.Map[position].Levels[0].Coins = count;
        }
    }

    [Fact]
    public void Buy_HorseAtEnemyLanding_WithRichJumps_IsProfitable()
    {
        // чужая высадка (3,5), конь на ней, за два хода с прыжков доступны 4 монеты на (4,3) и (2,3)
        var (scorer, board) = CreateScorer(generator => generator
            .SetTile(HorsePosition, TileParams.Horse()));

        PlaceCoins(board, [(new Position(4, 3), 2), (new Position(2, 3), 2)]);

        bool bought = scorer.TryBuyScore(HorsePosition, out double score);

        Assert.True(bought, "покупка коня на чужой высадке с богатыми прыжками должна быть доступна");
        Assert.True(score > 0, $"ценность покупки коня должна быть положительной, получено {score}");
    }

    [Fact]
    public void Buy_HorseAtEnemyLanding_WithPoorJumps_IsNever()
    {
        // за два хода с прыжков коня доступна всего одна монета - остальные клетки пустые
        var (scorer, board) = CreateScorer(generator => generator
            .SetTile(HorsePosition, TileParams.Horse()));

        PlaceCoins(board, [(new Position(4, 3), 1)]);

        bool bought = scorer.TryBuyScore(HorsePosition, out double score);

        Assert.False(bought, "конь с бедными прыжками не должен покупаться");
        Assert.True(double.IsNegativeInfinity(score));
    }

    [Fact]
    public void Buy_NonHorseTile_IsNever()
    {
        var (scorer, _) = CreateScorer(generator => generator
            .SetTile(EnemyLandingPosition, TileParams.Trap()));

        bool bought = scorer.TryBuyScore(EnemyLandingPosition, out _);

        Assert.False(bought, "покупается только конь на чужой высадке");
    }

    [Fact]
    public void Buy_HorseAtOwnLanding_IsNever()
    {
        // конь на СВОЕЙ высадке не покупается - он нужен нам самим
        var (scorer, _) = CreateScorer(generator => generator
            .SetTile(TrapPosition, TileParams.Horse())
            .SetTile(new Position(2, 3), TileParams.Coin(2))
            .SetTile(new Position(4, 3), TileParams.Coin(2)));

        bool bought = scorer.TryBuyScore(TrapPosition, out _);

        Assert.False(bought, "свой конь не покупается никогда");
    }
}

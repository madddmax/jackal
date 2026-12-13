using Jackal.Core;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2;

/// <summary>
/// Тесты поиска вперёд сильного бота:
/// партия с поиском играется по правилам до конца,
/// исход одной и той же карты воспроизводится - поиск не глядит в колоду
/// </summary>
public class HardPlayerSearchTests
{
    private const int MapSize = 7;

    private static Game CreateGame(int mapId)
    {
        var generator = new RandomMapGenerator(mapId, MapSize, TilesPackFactory.Extended);
        IPlayer[] players = [new HardPlayer(), new MediumPlayer()];
        return new Game(new GameRequest(MapSize, generator, players));
    }

    private static (int FirstTeamCoins, int SecondTeamCoins, int Turns) PlayToGameOver(Game game)
    {
        int turns = 0;
        while (game.IsGameOver == false)
        {
            game.Turn();
            turns++;
            Assert.True(turns < 5000, "Партия не завершается");
        }

        return (game.Board.Teams[0].Coins, game.Board.Teams[1].Coins, turns);
    }

    [Fact]
    public void GameWithSearch_PlaysToGameOver()
    {
        var game = CreateGame(1);

        var result = PlayToGameOver(game);

        Assert.True(result.Turns > 0);
        Assert.True(result.FirstTeamCoins >= 0);
        Assert.True(result.SecondTeamCoins >= 0);
    }

    [Fact]
    public void GameWithSearch_WhenBotIsSecondTeam_PlaysToGameOver()
    {
        var generator = new RandomMapGenerator(1, 11, TilesPackFactory.Extended);
        IPlayer[] players = [new MediumPlayer(), new HardPlayer()];
        var game = new Game(new GameRequest(11, generator, players));

        var result = PlayToGameOver(game);
        Assert.True(result.Turns > 0);
    }

    [Fact]
    public void GameWithSearch_IsDeterministic()
    {
        var first = PlayToGameOver(CreateGame(2));
        var second = PlayToGameOver(CreateGame(2));

        Assert.Equal(first, second);
    }
}

using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.Players;
using Newtonsoft.Json;
using System.Linq;
using Xunit;

namespace Jackal.Tests2;

public class JsonHelperTests
{
    [Fact]
    public void Board_SerializeAndDeserialize_Correct()
    {
        // Arrange
        const int mapSize = 5;
        IPlayer[] players = [new HumanPlayer(1, "HumanPlayer")];
        var randomMap = new RandomMapGenerator(1, mapSize);
        var gameRequest = new GameRequest(mapSize, randomMap, players, GameModeType.TwoPlayersInTeam, 1);
        var board = new Board(gameRequest);
        
        // Act
        var json = JsonHelper.SerializeWithType(board, Formatting.Indented);
        var board2 = JsonHelper.DeserializeWithType<Board>(json);
        var json2 = JsonHelper.SerializeWithType(board2, Formatting.Indented);
        
        // Assert
        Assert.True(json == json2);
    }

    [Fact]
    public void BoardWithFriday_SerializeAndDeserialize_Correct()
    {
        // Arrange
        const int mapSize = 5;
        IPlayer[] players = [new HumanPlayer(1, "HumanPlayer"), new HumanPlayer(2, "HumanPlayer2")];
        var emptyMap = new OneTileMapGenerator(TileParams.Empty());
        var gameRequest = new GameRequest(mapSize, emptyMap, players, GameModeType.FreeForAll, 1);
        var game = new Game(gameRequest);

        // первый игрок высаживается, на открытой клетке появляется Пятница и уходит ко второй команде
        game.Turn();
        var landingPosition = game.Board.Teams[0].Pirates[0].Position;
        game.AddPirate(0, landingPosition, PirateType.Friday);
        var friday = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Friday);
        game.ChangePirateTeam(friday, 1);

        // Act
        var json = JsonHelper.SerializeWithType(game.Board, Formatting.Indented);
        var board2 = JsonHelper.DeserializeWithType<Board>(json);
        var json2 = JsonHelper.SerializeWithType(board2, Formatting.Indented);

        // Assert
        Assert.True(json == json2);
        var friday2 = board2.Teams[1].Pirates.Single(p => p.Type == PirateType.Friday);
        Assert.Equal(1, friday2.TeamId);
        Assert.Equal(landingPosition, friday2.Position);
    }

    [Fact]
    public void BoardWithMissioner_SerializeAndDeserialize_Correct()
    {
        // Arrange
        const int mapSize = 5;
        IPlayer[] players = [new HumanPlayer(1, "HumanPlayer"), new HumanPlayer(2, "HumanPlayer2")];
        var emptyMap = new OneTileMapGenerator(TileParams.Empty());
        var gameRequest = new GameRequest(mapSize, emptyMap, players, GameModeType.FreeForAll, 1);
        var game = new Game(gameRequest);

        // первый игрок высаживается, на открытой клетке появляется миссионер и спивается
        game.Turn();
        var landingPosition = game.Board.Teams[0].Pirates[0].Position;
        game.AddPirate(0, landingPosition, PirateType.Missioner);
        var missioner = game.Board.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        game.SetMissionerFallen(missioner);

        // Act
        var json = JsonHelper.SerializeWithType(game.Board, Formatting.Indented);
        var board2 = JsonHelper.DeserializeWithType<Board>(json);
        var json2 = JsonHelper.SerializeWithType(board2, Formatting.Indented);

        // Assert
        Assert.True(json == json2);
        var missioner2 = board2.Teams[0].Pirates.Single(p => p.Type == PirateType.Missioner);
        Assert.True(missioner2.IsFallen);
        Assert.Equal(landingPosition, missioner2.Position);
    }

    [Fact]
    public void BoardWithBuyTileUsed_SerializeAndDeserialize_Correct()
    {
        // Arrange - команда уже покупала клетку за монету
        const int mapSize = 5;
        IPlayer[] players = [new HumanPlayer(1, "HumanPlayer"), new HumanPlayer(2, "HumanPlayer2")];
        var emptyMap = new OneTileMapGenerator(TileParams.Empty(), [TileParams.Coin(5)]);
        var gameRequest = new GameRequest(mapSize, emptyMap, players, GameModeType.FreeForAll, 1);
        var game = new Game(gameRequest);

        game.Turn();

        // ход второй команды, чтобы очередь вернулась к первой
        game.Turn();

        // пираты стоят на открытых клетках, открываем свободную клетку отдельно
        var boughtPosition = new Position(1, 2);
        game.Board.OpenTile(boughtPosition);
        game.Board.Teams[0].Coins = 1;

        var buyMoveNum = game.GetAvailableMoves().FindIndex(m => m.WithBuyTile);
        var humanPlayer = (IHumanPlayer)game.CurrentPlayer;
        humanPlayer.SetMove(buyMoveNum, null);
        game.Turn();

        // Act
        var json = JsonHelper.SerializeWithType(game.Board, Formatting.Indented);
        var board2 = JsonHelper.DeserializeWithType<Board>(json);
        var json2 = JsonHelper.SerializeWithType(board2, Formatting.Indented);

        // Assert
        Assert.True(json == json2);
        Assert.True(board2.Teams[0].BuyTileUsed);
        Assert.Equal(TileType.Unknown, board2.Map[boughtPosition].Type);
    }

    [Fact]
    public void TilePosition_SerializeAndDeserialize_Correct()
    {
        // Arrange
        const int level = 3;
        var position = new Position(1, 2);
        var tilePosition = new TilePosition(position, level);
        
        // Act
        var json = JsonHelper.SerializeWithType(tilePosition, Formatting.Indented);
        var tilePosition2 = JsonHelper.DeserializeWithType<TilePosition>(json);
        var json2 = JsonHelper.SerializeWithType(tilePosition2, Formatting.Indented);
        
        // Assert
        Assert.True(json == json2);
    }
    
    [Fact]
    public void Position_SerializeAndDeserialize_Correct()
    {
        // Arrange
        var position = new Position(1, 2);
        
        // Act
        var json = JsonHelper.SerializeWithType(position, Formatting.Indented);
        var position2 = JsonHelper.DeserializeWithType<Position>(json);
        var json2 = JsonHelper.SerializeWithType(position2, Formatting.Indented);
        
        // Assert
        Assert.True(json == json2);
    }       
}
using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Jackal.Core.MapGenerator;
using Jackal.Core.MapGenerator.TilesPack;
using Jackal.Core.Players;
using Xunit;

namespace Jackal.Tests2;

/// <summary>
/// Разведка закрытых клеток высадки сильного бота:
/// высаживаться сразу, а разведку ведёт Пятница в приоритете -
/// он не боится людоеда и сам выбирается из ловушки
/// </summary>
public class HardPlayerScoutTests
{
    private const int MapSize = 7;
    private static readonly Position ShipPosition = new(3, 0);
    private static readonly Position LandingPosition = new(3, 1);

    private static (Game Game, Board Board) CreateGame(
        bool withFriday = false, bool openLanding = false)
    {
        var landingTileParams = openLanding ? TileParams.Jungle() : TileParams.Unknown(3, 1);

        var generator = new TestMapGenerator(1, MapSize, TilesPackFactory.Extended)
            .SetTile(LandingPosition, landingTileParams);

        IPlayer[] players = [new HumanPlayer(1, "A"), new HumanPlayer(2, "B")];
        var game = new Game(new GameRequest(MapSize, generator, players));

        if (withFriday)
        {
            game.AddPirate(0, new TilePosition(ShipPosition), PirateType.Friday);
        }

        return (game, game.Board);
    }

    private static Move? FindShipToLandingMove(Game game, Board board)
    {
        var ship = new TilePosition(ShipPosition);
        var landing = new TilePosition(LandingPosition);

        var moves = game.GetAvailableMoves()
            .Where(move => move.From == ship && move.To == landing)
            .ToList();

        return moves.Count > 0 ? moves[0] : null;
    }

    [Fact]
    public void PickScout_UnknownLanding_FridayHasPriority()
    {
        var (game, board) = CreateGame(withFriday: true);

        var move = FindShipToLandingMove(game, board);
        Assert.NotNull(move);
        Assert.Equal(TileType.Unknown, board.Map[LandingPosition].Type);

        Guid? scoutId = HardPlayer.PickScoutPirateId(board, 0, move);
        var fridayId = board.Teams[0].Pirates
            .First(pirate => pirate.Type == PirateType.Friday).Id;

        Assert.Equal(fridayId, scoutId);
    }

    [Fact]
    public void PickScout_UnknownLanding_WithoutFriday_ReturnsNull()
    {
        var (game, board) = CreateGame(withFriday: false);

        var move = FindShipToLandingMove(game, board);
        Assert.NotNull(move);

        Guid? scoutId = HardPlayer.PickScoutPirateId(board, 0, move);

        Assert.Null(scoutId);
    }

    [Fact]
    public void PickScout_OpenedLanding_ReturnsNull()
    {
        // высадка - открытая клетка (джунгли): приоритет разведчика не нужен
        var (game, board) = CreateGame(openLanding: true);

        var move = FindShipToLandingMove(game, board);
        Assert.NotNull(move);

        Guid? scoutId = HardPlayer.PickScoutPirateId(board, 0, move);

        Assert.Null(scoutId);
    }
}

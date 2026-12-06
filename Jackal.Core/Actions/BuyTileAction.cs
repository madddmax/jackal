using System;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Actions;

/// <summary>
/// Покупка новой клетки за монету:
/// монета списывается со счета команды,
/// выбранная открытая клетка заменяется закрытой клеткой,
/// полученной из генератора - следующей неиспользованной клеткой колоды
/// </summary>
public class BuyTileAction(TilePosition to) : IGameAction
{
    private readonly TilePosition To = to;

    public void Act(Game game, Pirate pirate)
    {
        Board board = game.Board;
        Team ourTeam = board.Teams[pirate.TeamId];
        Team? allyTeam = ourTeam.AllyTeamId.HasValue
            ? board.Teams[ourTeam.AllyTeamId.Value]
            : null;

        if (ourTeam.BuyTileUsed || (allyTeam != null && allyTeam.BuyTileUsed))
            throw new Exception("Buy tile already used");

        if (game.BuyTileTurnCount >= Constants.MaxBuyTilePerGame)
            throw new Exception("Buy tile turn count exceeded");

        // монету можно потратить как со счета своей команды, так и команды-союзника,
        // в режиме 2х2 счета команд синхронизированы: монеты заносятся на корабли обеих команд
        if (ourTeam.Coins == 0 && (allyTeam == null || allyTeam.Coins == 0))
            throw new Exception("No coins");

        if (board.Generator.HasUnassignedTiles == false)
            throw new Exception("No unassigned tiles");

        if (board.AllTiles(x => x.Type == TileType.Unknown).Any() == false)
            throw new Exception("No unknown tiles");

        // пещеру при ровно двух открытых пещерах можно купить, только если обе пустые
        if (board.CanBuyHole(To.Position) == false)
            throw new Exception("Hole with two open holes is not empty");

        if (ourTeam.Coins > 0)
            ourTeam.Coins -= 1;

        if (allyTeam != null && allyTeam.Coins > 0)
            allyTeam.Coins -= 1;

        ourTeam.BuyTileUsed = true;
        if (allyTeam != null)
            allyTeam.BuyTileUsed = true;

        game.BuyTileTurnCount += 1;

        // потраченная монета выбывает из игры
        game.LostCoins += 1;

        // выбранная клетка заменяется закрытой клеткой из колоды -
        // когда её откроют, она возьмётся из генератора уже с новым содержимым
        board.Generator.TakeNextUnassignedTile(To.Position);
        board.Map[To.Position] = new Tile(TileParams.Unknown(To.Position.X, To.Position.Y));
    }
}

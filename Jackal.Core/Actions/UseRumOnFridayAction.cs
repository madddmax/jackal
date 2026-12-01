using System;
using System.Linq;
using Jackal.Core.Domain;

namespace Jackal.Core.Actions;

/// <summary>
/// Использование бутылки с ромом на выбранной Пятнице:
/// бутылка тратится, Пятница исчезает,
/// а команда получает еще один ход без возможности тратить бутылки
/// </summary>
public class UseRumOnFridayAction(Guid targetPirateId) : IGameAction
{
    private readonly Guid TargetPirateId = targetPirateId;

    public void Act(Game game, Pirate pirate)
    {
        Board board = game.Board;
        Team ourTeam = board.Teams[pirate.TeamId];
        Team? allyTeam = ourTeam.AllyTeamId.HasValue
            ? board.Teams[ourTeam.AllyTeamId.Value]
            : null;

        // бутылку можно потратить как из запаса своей команды, так и команды-союзника,
        // в режиме 2х2 запас союзников синхронизирован: найденные бутылки добавляются обеим командам
        if (ourTeam.RumBottles == 0 && (allyTeam == null || allyTeam.RumBottles == 0))
            throw new Exception("No rum bottles");

        // на одной клетке может стоять несколько Пятниц - ром тратится на выбранную
        var friday = board.AllPirates
            .Single(x => x.Id == TargetPirateId && x.Type == PirateType.Friday);

        if (ourTeam.RumBottles > 0)
            ourTeam.RumBottles -= 1;

        if (allyTeam != null && allyTeam.RumBottles > 0)
            allyTeam.RumBottles -= 1;

        // Пятница исчезает так же, как при встрече с ромом на клетке
        game.KillPirate(friday);
        game.ExtraTurnPending = true;
        game.SubTurn.RumBottleUsed = true;
    }
}

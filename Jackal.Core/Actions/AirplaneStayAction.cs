using Jackal.Core.Domain;

namespace Jackal.Core.Actions;

/// <summary>
/// Отказ от полета на самолете: пират остается на клетке,
/// самолет не расходуется, дополнительный ход не требуется
/// </summary>
internal class AirplaneStayAction : IGameAction
{
    public void Act(Game game, Pirate pirate)
    {
        // пират никуда не уходит, ход на этом заканчивается
    }
}

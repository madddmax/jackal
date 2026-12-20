namespace Jackal.Core.Players;

/// <summary>
/// Вид особого решения сильного бота: разыгранный разлом или покупка клетки
/// </summary>
public enum HardDecisionKind
{
    /// <summary>
    /// Разыгран разлом (выбрана вторая клетка обмена)
    /// </summary>
    QuakeSwap,

    /// <summary>
    /// Куплена клетка за монету
    /// </summary>
    Buy
}

/// <summary>
/// Особое решение сильного бота с его ценностью - для телеметрии арены:
/// как часто срабатывают разлом и покупка и насколько по доктрине они разыгрываются
/// </summary>
/// <param name="Kind">Вид решения</param>
/// <param name="Score">Ценность решения в монетах</param>
public sealed record HardDecision(HardDecisionKind Kind, double Score);

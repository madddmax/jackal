using System.Collections.Generic;
using Jackal.Core.Domain;

namespace Jackal.Core;

/// <summary>
/// Задача на поиск доступных ходов
/// </summary>
/// <param name="TeamId">ИД команды</param>
/// <param name="Source">Текущая позиция</param>
/// <param name="Prev">Предыдущая позиция</param>
/// <param name="PirateType">Тип пирата, которым ходим</param>
/// <param name="PirateIsFallen">Спился ли пират (для миссионера - после первого использования рома)</param>
public record AvailableMovesTask(
    int TeamId,
    TilePosition Source,
    TilePosition Prev,
    PirateType PirateType = PirateType.Usual,
    bool PirateIsFallen = false)
{
    /// <summary>
    /// Просмотренные позиции
    /// </summary>
    public List<CheckedPosition> AlreadyCheckedList = [];

    /// <summary>
    /// Отложенные ходы - принудительный нырок в воду со льда или с только что открытого коня,
    /// добавляются в результат только если других ходов нет
    /// </summary>
    public List<AvailableMove> ForcedWaterDives = [];

    /// <summary>
    /// Отложенные ходы - ходы миссионера в обычном состоянии, которые он не выбирает сам:
    /// на пушку с соперником в месте приземления и на клетку с ромом,
    /// куда его заносит только что открытая стрелка или лёд и куда он попадает с только что открытого коня;
    /// добавляются в результат только если других ходов нет
    /// </summary>
    public List<AvailableMove> ForcedMissionerMoves = [];

    /// <summary>
    /// Вынужденные ходы Пятницы на клетку с ромом, куда его заносит только что открытая стрелка или лёд:
    /// игроку они не предлагаются - Пятница не ходит за ромом, -
    /// а если другого продолжения хода нет, ход разыгрывается сразу (см. MovingAction):
    /// Пятница выпивает одну бутылку и гибнет, остальные бутылки уходят команде
    /// </summary>
    public List<AvailableMove> ForcedFridayRumMoves = [];
}
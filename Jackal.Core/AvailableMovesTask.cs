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
public record AvailableMovesTask(int TeamId, TilePosition Source, TilePosition Prev, PirateType PirateType = PirateType.Usual)
{
    /// <summary>
    /// Просмотренные позиции
    /// </summary>
    public List<CheckedPosition> AlreadyCheckedList = [];
}
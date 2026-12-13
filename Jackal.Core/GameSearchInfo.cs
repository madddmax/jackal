using Jackal.Core.Domain;

namespace Jackal.Core;

/// <summary>
/// Состояние игры вне карты и команд: счётчики хода и продолжение составного хода.
/// Нужно боту для поиска вперёд - играть развитие позиции на копии игры.
/// Секретных данных не содержит: всё это открыто и без поиска.
/// Заполняется только при выборе хода (в Game.Turn)
/// </summary>
public sealed class GameSearchInfo
{
    /// <summary>
    /// Номер текущего хода: определяет, какая команда ходит
    /// </summary>
    public int TurnNumber;

    /// <summary>
    /// Сколько ходов подряд команды не могли сделать ход
    /// </summary>
    public int TurnsWithoutMoves;

    /// <summary>
    /// Последний ход, когда производилось действие:
    /// открытие новой клетки или перенос монеты
    /// </summary>
    public int LastActionTurnNumber;

    /// <summary>
    /// Открытое золото на карте
    /// </summary>
    public int CoinsOnMap;

    /// <summary>
    /// Потерянные монеты
    /// </summary>
    public int LostCoins;

    /// <summary>
    /// Сколько раз за игру покупали клетку за монету
    /// </summary>
    public int BuyTileTurnCount;

    /// <summary>
    /// Ожидается дополнительный ход той же команды
    /// после использования рома на миссионере или Пятнице
    /// </summary>
    public bool ExtraTurnPending;

    /// <summary>
    /// Состояние дополнительного хода
    /// </summary>
    public SubTurnState SubTurn = new();

    /// <summary>
    /// Пират, которому требуется дополнительный ход
    /// </summary>
    public Pirate? NeedSubTurnPirate;

    /// <summary>
    /// Предыдущая позиция пирата, которому требуется дополнительный ход
    /// </summary>
    public TilePosition? PrevSubTurnPosition;

    /// <summary>
    /// Режим игры
    /// </summary>
    public GameModeType GameMode = GameModeType.FreeForAll;
}

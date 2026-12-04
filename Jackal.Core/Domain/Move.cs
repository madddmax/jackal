using System;
using Newtonsoft.Json;

namespace Jackal.Core.Domain;

/// <summary>
/// Ход
/// </summary>
[method: JsonConstructor]
public record Move(TilePosition From, TilePosition To, Position? Prev, MoveType Type = MoveType.Usual,
    bool IsShipMoving = false)
{
    /// <summary>
    /// Откуда идем
    /// </summary>
    [JsonProperty] 
    public readonly TilePosition From = From ?? throw new ArgumentException(nameof(From));
        
    /// <summary>
    /// Куда идем
    /// </summary>
    [JsonProperty] 
    public readonly TilePosition To = To ?? throw new ArgumentException(nameof(To));

    /// <summary>
    /// Предыдущая позиция
    /// </summary>
    [JsonProperty]
    public readonly Position? Prev = Prev;
    
    /// <summary>
    /// Тип хода
    /// </summary>
    [JsonProperty]
    public readonly MoveType Type = Type;

    /// <summary>
    /// Сдвиг своего или союзного корабля
    /// </summary>
    [JsonProperty]
    public readonly bool IsShipMoving = IsShipMoving;

    /// <summary>
    /// ИД пирата-цели (Пятницы или миссионера), на которого тратится ром
    /// </summary>
    [JsonProperty]
    public Guid? TargetPirateId { get; init; }

    /// <summary>
    /// Ход идёт через проходную клетку (стрелку, коня, льда, крокодила):
    /// с клетки, где стоит миссионер в обычном состоянии, запрещена только прямая атака.
    /// Заполняется при генерации ходов, на равенство ходов не влияет, клиенту не передаётся
    /// </summary>
    [JsonIgnore]
    public bool ViaPassThrough { get; init; }

    /// <summary>
    /// Ходы равны, если совпадают клетки, тип и цель рома:
    /// прямой ход и ход через проходную клетку в ту же клетку - это один ход
    /// </summary>
    public virtual bool Equals(Move? other)
    {
        if (ReferenceEquals(this, other)) return true;
        return other != null &&
               EqualityContract == other.EqualityContract &&
               From == other.From &&
               To == other.To &&
               Prev == other.Prev &&
               Type == other.Type &&
               IsShipMoving == other.IsShipMoving &&
               TargetPirateId == other.TargetPirateId;
    }

    public override int GetHashCode() => HashCode.Combine(From, To, Prev, Type, IsShipMoving, TargetPirateId);

    /// <summary>
    /// Использовать бутылку с ромом
    /// </summary>
    public bool WithRumBottle =>
        Type is MoveType.WithRumBottle or MoveType.WithRumBottleAndCoin or MoveType.WithRumBottleAndBigCoin;
    
    /// <summary>
    /// Перенос монеты
    /// </summary>
    public bool WithCoin => Type is MoveType.WithCoin or MoveType.WithRumBottleAndCoin;

    /// <summary>
    /// Перенос большой монеты
    /// </summary>
    public bool WithBigCoin => Type is MoveType.WithBigCoin or MoveType.WithRumBottleAndBigCoin;
    
    /// <summary>
    /// Воскрешение пирата на бабе
    /// </summary>
    public bool WithRespawn => Type == MoveType.WithRespawn;

    /// <summary>
    /// Открытие неизвестной клетки с маяка
    /// </summary>
    public bool WithLighthouse => Type == MoveType.WithLighthouse;

    /// <summary>
    /// Выбор первой клетки для разлома
    /// </summary>
    public bool WithQuakeFirst => Type == MoveType.WithQuakeFirst;
    
    /// <summary>
    /// Выбор второй клетки для разлома
    /// </summary>
    public bool WithQuakeLast => Type == MoveType.WithQuakeLast;

    /// <summary>
    /// Использование бутылки с ромом на миссионере
    /// </summary>
    public bool WithRumOnMissioner => Type == MoveType.WithRumOnMissioner;

    /// <summary>
    /// Использование бутылки с ромом на Пятнице
    /// </summary>
    public bool WithRumOnFriday => Type == MoveType.WithRumOnFriday;

    /// <summary>
    /// Покупка новой клетки за монету
    /// </summary>
    public bool WithBuyTile => Type == MoveType.WithBuyTile;

    /// <summary>
    /// Отказ от полета на самолете - пират остается на клетке
    /// </summary>
    public bool WithAirplaneStay => Type == MoveType.WithAirplaneStay;

    /// <summary>
    /// Ход перемещает героя - всё, кроме воскрешения, отказа от полета, рома на герое,
    /// покупки клетки, разлома и просмотра с маяка
    /// </summary>
    public bool IsPirateMoving =>
        Type is MoveType.Usual or MoveType.WithCoin or MoveType.WithBigCoin or MoveType.WithRumBottle
            or MoveType.WithRumBottleAndCoin or MoveType.WithRumBottleAndBigCoin;
}
namespace Jackal.Core.Domain;

/// <summary>
/// Тип хода
/// </summary>
public enum MoveType
{
    /// <summary>
    /// Обычный
    /// </summary>
    Usual = 0,
        
    /// <summary>
    /// Перенос монеты
    /// </summary>
    WithCoin = 1,
       
    /// <summary>
    /// Перенос большой монеты
    /// </summary>
    WithBigCoin = 2,
    
    /// <summary>
    /// Выход за бутылку с ромом
    /// </summary>
    WithRumBottle = 3,
    
    /// <summary>
    /// Выход за бутылку с ромом с монетой
    /// </summary>
    WithRumBottleAndCoin = 4,
    
    /// <summary>
    /// Выход за бутылку с ромом с большой монетой
    /// </summary>
    WithRumBottleAndBigCoin = 5,
    
    /// <summary>
    /// Воскрешение пирата на бабе
    /// </summary>
    WithRespawn = 6,
        
    /// <summary>
    /// Открытие неизвестной клетки с маяка
    /// </summary>
    WithLighthouse = 7,
    
    /// <summary>
    /// Выбор первой клетки для разлома
    /// </summary>
    WithQuakeFirst = 8,
    
    /// <summary>
    /// Выбор второй клетки для разлома
    /// </summary>
    WithQuakeLast = 9,

    /// <summary>
    /// Использование бутылки с ромом на миссионере
    /// </summary>
    WithRumOnMissioner = 10,

    /// <summary>
    /// Покупка новой клетки за монету
    /// </summary>
    WithBuyTile = 11,

    /// <summary>
    /// Отказ от полета на самолете - пират остается на клетке
    /// </summary>
    WithAirplaneStay = 12,

    /// <summary>
    /// Использование бутылки с ромом на Пятнице
    /// </summary>
    WithRumOnFriday = 13,
};
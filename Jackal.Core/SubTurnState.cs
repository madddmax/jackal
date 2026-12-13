namespace Jackal.Core;

/// <summary>
/// Состояние дополнительного хода
/// </summary>
public class SubTurnState
{
    /// <summary>
    /// Полет на самолете
    /// </summary>
    public bool AirplaneFlying { get; set; }

    /// <summary>
    /// Пират только что зашел на неиспользованный самолет -
    /// в этом ходе он может остаться на клетке, отказавшись от полета
    /// </summary>
    public bool AirplaneEntered { get; set; }
        
    /// <summary>
    /// Количество просмотров карты с маяка
    /// </summary>
    public int LighthouseViewCount { get; set; }
    
    /// <summary>
    /// Падение в дыру
    /// </summary>
    public bool FallingInTheHole { get; set; }

    /// <summary>
    /// Фаза разлома:
    /// 2 - выбираем первую клетку для обмена,
    /// 1 - выбираем вторую клетку
    /// 0 - конец
    /// </summary>
    public int QuakePhase { get; set; }
    
    /// <summary>
    /// Ход за бутылку с ромом
    /// </summary>
    public bool DrinkRumBottle { get; set; }

    /// <summary>
    /// Бутылка с ромом уже потрачена в этом ходе
    /// (использование рома на миссионере или Пятнице дает еще один ход,
    /// но ходы за бутылку в нем больше недоступны)
    /// </summary>
    public bool RumBottleUsed { get; set; }

    /// <summary>
    /// Ходы за другую команду при розыгрыше хи-хи травы
    /// </summary>
    public int CannabisTurnCount { get; set; }

    /// <summary>
    /// Хи-хи трава, открытая с маяка -
    /// сработает сразу после окончания всех просмотров карты с маяка
    /// </summary>
    public int PendingCannabisCount { get; set; }

    /// <summary>
    /// Продолжение составного хода сразу после открытия новой клетки
    /// </summary>
    public bool TileJustOpened { get; set; }

    public void Clear()
    {
        AirplaneFlying = false;
        AirplaneEntered = false;
        LighthouseViewCount = 0;
        FallingInTheHole = false;
        QuakePhase = 0;
        DrinkRumBottle = false;
        RumBottleUsed = false;
        CannabisTurnCount = CannabisTurnCount > 0 ? CannabisTurnCount - 1 : 0;
        PendingCannabisCount = 0;
        TileJustOpened = false;
    }

    /// <summary>
    /// Перенести состояние из другого экземпляра -
    /// у игры состояние дополнительного хода только своё
    /// </summary>
    public void CopyFrom(SubTurnState source)
    {
        AirplaneFlying = source.AirplaneFlying;
        AirplaneEntered = source.AirplaneEntered;
        LighthouseViewCount = source.LighthouseViewCount;
        FallingInTheHole = source.FallingInTheHole;
        QuakePhase = source.QuakePhase;
        DrinkRumBottle = source.DrinkRumBottle;
        RumBottleUsed = source.RumBottleUsed;
        CannabisTurnCount = source.CannabisTurnCount;
        PendingCannabisCount = source.PendingCannabisCount;
        TileJustOpened = source.TileJustOpened;
    }
}
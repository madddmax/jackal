namespace Jackal.Core.Players.Medium;

/// <summary>
/// Веса оценки хода бота сильной силы: всё считается в монетах.
/// Подобраны на арене против <see cref="MediumPlayer"/> и <see cref="EasyPlayer"/>
/// </summary>
internal static class ScoreWeights
{
    /// <summary>
    /// Во столько раз дешевле цель, до которой на один ход дальше:
    /// противник ходит осторожней и ближе - мы успеваем за дальними монетами
    /// </summary>
    internal const double Discount = 0.92;

    /// <summary>
    /// Ход с гибелью пирата
    /// </summary>
    internal const double DeathScore = -1000;

    /// <summary>
    /// Насколько ход к закрытой клетке привлекательней, чем монеты под ней.
    /// Множитель меньше единицы учитывает, что найденное золото ещё нести на корабль:
    /// за видимым золотом гоняться выгодней, чем бродить по белу свету
    /// </summary>
    internal const double ExploreFactor = 0.55;

    /// <summary>
    /// Ценность закрытой клетки, когда золота под закрытыми клетками уже не осталось
    /// </summary>
    internal const double ExploreInfo = 0.03;

    /// <summary>
    /// Штраф за клетку, куда дотянется пират противника: нашего отправят на корабль,
    /// и он потеряет путь обратно. Вполовину слабее, чем у <see cref="MediumPlayer"/>:
    /// противник редко бьёт просто так, а осторожный бот уступает клетки и темп
    /// </summary>
    internal const double ThreatPenalty = 0.15;

    /// <summary>
    /// Какая доля несомой монеты теряется, когда пират с ней попадает в опасную клетку
    /// </summary>
    internal const double ThreatCarryFactor = 0.8;

    /// <summary>
    /// Штраф за единственную открытую пещеру: пират застрянет в ней, пока не откроют вторую
    /// </summary>
    internal const double HolePenalty = 2.0;

    /// <summary>
    /// Награда за удар по пирату противника
    /// </summary>
    internal const double AttackBonus = 0.2;

    /// <summary>
    /// Какая доля спорных монет противника достаётся нам за удар:
    /// он теряет пройденный путь к монетам и начинает с корабля заново
    /// </summary>
    internal const double EnemyDenyShare = 0.5;

    /// <summary>
    /// Какая доля спорных монет переходит к нам вместе с Пятницей противника
    /// </summary>
    internal const double FridayDenyShare = 0.25;

    /// <summary>
    /// Награда за то, что противника отправили на корабль: чем дальше он от него стоял, тем лучше,
    /// не больше единицы
    /// </summary>
    internal const double AttackDistanceBonus = 0.04;

    /// <summary>
    /// Награда за Пятницу противника: он переходит на нашу сторону
    /// </summary>
    internal const double FridayBonus = 0.4;

    /// <summary>
    /// Цена бутылки рома
    /// </summary>
    internal const double RumCost = 0.25;

    /// <summary>
    /// Ценность возрождения погибшего пирата и похода за ним в деревню:
    /// новый пират стоит примерно как монета
    /// </summary>
    internal const double RespawnValue = 1.0;

    /// <summary>
    /// Бонус за каждую закрытую клетку рядом с открываемой: разведчик идёт туда,
    /// где неразведанного больше, и не оставляет за собой одиночных закрытых клеток
    /// </summary>
    internal const double ExploreDensityBonus = 0.002;

    /// <summary>
    /// Штраф за ход, которым пират остаётся на месте: при прочих равных лучше изменить позицию
    /// </summary>
    internal const double NoOpPenalty = 0.005;

    /// <summary>
    /// Сколько ходов пират в ловушке ждёт, пока свой не выручит: ловушка проходима, но дорога
    /// </summary>
    internal const double TrapDelay = 3.0;

    /// <summary>
    /// Награда за найденного Бен Ганна: ещё один пират в команде
    /// </summary>
    internal const double BenGunnBonus = 1.0;

    /// <summary>
    /// Награда за найденного героя: Пятницу или миссионера
    /// </summary>
    internal const double HeroBonus = 0.4;

    /// <summary>
    /// Награда за бутылку рома на клетке
    /// </summary>
    internal const double RumBottleBonus = 0.2;

    /// <summary>
    /// Награда за маяк: обзор до четырёх закрытых клеток
    /// </summary>
    internal const double LighthouseBonus = 0.3;

    /// <summary>
    /// Награда за неиспользованный самолёт: перелёт в любую точку острова тем же ходом
    /// </summary>
    internal const double AirplaneBonus = 0.3;

    /// <summary>
    /// Штраф за неиспользованную карамбу: всех пиратов уносит на корабли
    /// </summary>
    internal const double CarambaPenalty = 1.0;

    /// <summary>
    /// Штраф за неиспользованную хи-хи траву: следующие ходы команда делает чужими руками
    /// </summary>
    internal const double CannabisPenalty = 0.8;

    /// <summary>
    /// Штраф за неиспользованный разлом: клетку приходится разыгрывать
    /// </summary>
    internal const double QuakePenalty = 0.2;

    /// <summary>
    /// Штраф за отказ от полёта: ход потрачен, а самолёт мог унести пирата
    /// </summary>
    internal const double AirplaneStayPenalty = 0.3;

    /// <summary>
    /// Штраф за гибель своего пирата, на которого наехал корабль
    /// </summary>
    internal const double ShipCrashPenalty = 3.0;

    /// <summary>
    /// Награда за вражеского пловца, на которого наехал корабль
    /// </summary>
    internal const double ShipCrashBonus = 1.5;

    /// <summary>
    /// Сколько открытых монет должно быть доступно с прыжков коня на высадке противника,
    /// чтобы покупать конь стоил своей монеты
    /// </summary>
    internal const int BuyDenyMinJumpCoins = 3;
}

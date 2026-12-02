namespace JackalWebHost2.Models;

public class DrawMove
{
    public int MoveNum;
    public PiratePosition From;
    public PiratePosition To;
    public DrawPosition? Prev;
    public bool IsShipMoving;
    public bool WithCoin;
    public bool WithBigCoin;
    public bool WithRumBottle;
    public bool WithRumOnMissioner;
    public bool WithRumOnFriday;
    public bool WithRespawn;
    public bool WithLighthouse;
    public bool WithQuakeFirst;
    public bool WithQuakeLast;
    public bool WithCannabis;
    public bool WithBuyTile;
    public bool WithAirplaneStay;
    public Guid? TargetPirateId;
    // герои, для которых ход заканчивается гибелью - шаг на людоеда, на чужой корабль,
    // встреча Пятницы с миссионером в обычном состоянии
    public List<Guid>? DeathPirateIds;
}
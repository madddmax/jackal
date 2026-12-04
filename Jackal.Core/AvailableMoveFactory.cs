using System;
using Jackal.Core.Actions;
using Jackal.Core.Domain;

namespace Jackal.Core;

public static class AvailableMoveFactory
{
    public static AvailableMove RespawnMove(TilePosition from, TilePosition to)
    {
        var respawnAction = new RespawnAction();
        return new AvailableMove(from, to, respawnAction)
        {
            MoveType = MoveType.WithRespawn
        };
    }

    public static AvailableMove RumOnMissionerMove(TilePosition from, TilePosition to, Guid targetPirateId)
    {
        var useRumOnMissionerAction = new UseRumOnMissionerAction(targetPirateId);
        return new AvailableMove(from, to, useRumOnMissionerAction)
        {
            MoveType = MoveType.WithRumOnMissioner,
            TargetPirateId = targetPirateId
        };
    }

    public static AvailableMove RumOnFridayMove(TilePosition from, TilePosition to, Guid targetPirateId)
    {
        var useRumOnFridayAction = new UseRumOnFridayAction(targetPirateId);
        return new AvailableMove(from, to, useRumOnFridayAction)
        {
            MoveType = MoveType.WithRumOnFriday,
            TargetPirateId = targetPirateId
        };
    }

    public static AvailableMove BuyTileMove(TilePosition from, TilePosition to)
    {
        var buyTileAction = new BuyTileAction(to);
        return new AvailableMove(from, to, buyTileAction)
        {
            MoveType = MoveType.WithBuyTile
        };
    }

    public static AvailableMove AirplaneStayMove(TilePosition from)
    {
        var airplaneStayAction = new AirplaneStayAction();
        return new AvailableMove(from, from, airplaneStayAction)
        {
            MoveType = MoveType.WithAirplaneStay
        };
    }

    public static AvailableMove QuakeMove(TilePosition from, TilePosition to, TilePosition prev, int quakePhase)
    {
        var quakeAction = new QuakeAction(prev, to);
        return new AvailableMove(from, to, quakeAction)
        {
            MoveType = quakePhase == 2 ? MoveType.WithQuakeFirst : MoveType.WithQuakeLast
        };
    }

    public static AvailableMove UsualMove(
        TilePosition from, TilePosition to, TilePosition prev, bool isShipMoving = false, bool viaPassThrough = false)
    {
        var moving = new MovingAction(from, to, prev, isShipMoving);
        return new AvailableMove(from, to, moving)
        {
            IsShipMoving = isShipMoving,
            ViaPassThrough = viaPassThrough
        };
    }

    public static AvailableMove CoinMove(TilePosition from, TilePosition to, TilePosition prev, bool viaPassThrough = false)
    {
        var movingWithCoin = new MovingWithCoinAction(from, to, prev);
        return new AvailableMove(from, to, movingWithCoin)
        {
            MoveType = MoveType.WithCoin,
            ViaPassThrough = viaPassThrough
        };
    }
    
    public static AvailableMove BigCoinMove(TilePosition from, TilePosition to, TilePosition prev, bool viaPassThrough = false)
    {
        var movingWithBigCoin = new MovingWithBigCoinAction(from, to, prev);
        return new AvailableMove(from, to, movingWithBigCoin)
        {
            MoveType = MoveType.WithBigCoin,
            ViaPassThrough = viaPassThrough
        };
    }
}
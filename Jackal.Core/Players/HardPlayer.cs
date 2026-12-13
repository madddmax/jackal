using System;

namespace Jackal.Core.Players;

public class HardPlayer : IPlayer
{
    public void OnNewGame()
    {
    }

    public (int moveNum, Guid? pirateId) OnMove(GameState gameState)
    {
        return (0, null);
    }
}

using System;
using Jackal.Core.Domain;
using Xunit;

namespace Jackal.Tests2.GameTests;

/// <summary>
/// Прямой ход и ход через проходную клетку (стрелку, коня, льда, крокодила) в одну клетку - это один ход
/// </summary>
public class MoveTests
{
    [Fact]
    public void DirectMove_AndViaPassThroughMoveToSameTile_AreEqual()
    {
        // Arrange
        var directMove = new Move(new TilePosition(2, 1), new TilePosition(2, 2), null);
        var viaArrowMove = directMove with { ViaPassThrough = true };

        // Assert - путь через проходную клетку на равенство и хеш не влияет
        Assert.Equal(directMove, viaArrowMove);
        Assert.Equal(directMove.GetHashCode(), viaArrowMove.GetHashCode());
    }

    [Fact]
    public void Moves_WithDifferentTilesTypeOrRumTarget_AreNotEqual()
    {
        // Arrange
        var move = new Move(new TilePosition(2, 1), new TilePosition(2, 2), null);

        // Assert
        Assert.NotEqual(move, new Move(new TilePosition(2, 1), new TilePosition(2, 3), null));
        Assert.NotEqual(move, new Move(new TilePosition(1, 1), new TilePosition(2, 2), null));
        Assert.NotEqual(move, new Move(new TilePosition(2, 1), new TilePosition(2, 2), null, MoveType.WithCoin));
        Assert.NotEqual(move, new Move(new TilePosition(2, 1), new TilePosition(2, 2), null) { TargetPirateId = Guid.NewGuid() });
    }
}

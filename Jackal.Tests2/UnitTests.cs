using System;
using System.Collections.Generic;
using System.Linq;
using Jackal.Core;
using Jackal.Core.Domain;
using Xunit;

namespace Jackal.Tests2;

public class UnitTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OwnAndEnemyPiratesOnOneLevel_HasNoEnemy_ReturnFalseWhoeverCameFirst(bool ownFirst)
    {
        // Arrange - на одном уровне клетки свой пират и чужой
        var position = new TilePosition(2, 2);
        var level = new TileLevel(position);
        var ownPirate = new Pirate(0, position, PirateType.Usual);
        var enemyPirate = new Pirate(1, position, PirateType.Usual);

        if (ownFirst)
        {
            level.Pirates.Add(ownPirate);
        }

        level.Pirates.Add(enemyPirate);

        if (!ownFirst)
        {
            level.Pirates.Add(ownPirate);
        }

        // Assert - враг на уровне есть, кто бы ни оказался первым в списке пиратов
        Assert.False(level.HasNoEnemy([1]));
        Assert.True(level.HasNoEnemy([2]));
    }

    [Fact]
    public void TestPermutations()
    {
        Assert.True(Utils.Factorial(0) == 1);
        Assert.True(Utils.Factorial(1) == 1);
        Assert.True(Utils.Factorial(4) == 4 * 3 * 2 * 1);

        Console.WriteLine("Permutations:");
        HashSet<string> hashSet=new HashSet<string>();
        for (int i = 0; i < Utils.Factorial(4); i++)
        {
            var rec = Utils.GetPermutation(i, new[] {"1", "2", "3", "4"});
            var val = string.Join(",", rec.ToArray());
            Assert.True(hashSet.Contains(val) == false);
            Console.WriteLine("{0}: {1}", i, val);
        }
        var set1 = Utils.GetPermutation(0, new[] {"1", "2", "3", "4"});
        var set2 = Utils.GetPermutation(Utils.Factorial(4), new[] {"1", "2", "3", "4"});
        Assert.True(set1.SequenceEqual(set2));
    }

    [Fact]
    public void TestArrowsHelper()
    {
        var rez = ArrowsCodesHelper.DoRotate(255);
        Assert.True(rez==255);

        for (int code = 0; code <= 255; code++)
        {
            int test = code;
            for (int i = 1; i <= 4; i++)
                test = ArrowsCodesHelper.DoRotate(test);
            Assert.True(code == test);
        }
    }
}
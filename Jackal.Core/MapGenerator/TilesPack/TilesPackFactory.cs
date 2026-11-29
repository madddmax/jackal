using System.Collections.Generic;

namespace Jackal.Core.MapGenerator.TilesPack;

public static class TilesPackFactory
{
    public const string Extended = "extended";
    public const string Basic = "basic";
    public const string BasicExpansion = "basic+expansion";
    public const string TreasuryIsland = "treasury-island";
    public const string Fast = "fast";
    public const string Imbalance = "imbalance";
    public const string AllGold = "all-gold";
    public const string Testing = "testing";
    
    public static string CheckName(string? name) =>
        name switch
        {
            Basic => Basic,
            BasicExpansion => BasicExpansion,
            TreasuryIsland => TreasuryIsland,
            Fast => Fast,
            Imbalance => Imbalance,
            AllGold => AllGold,
            Testing => Testing,
            _ => Extended
        };
    
    public static ITilesPack Create(string? name) =>
        name switch
        {
            Basic => new BasicTilesPack(),
            BasicExpansion => new BasicExpansionTilesPack(),
            TreasuryIsland => new TreasuryIslandTilesPack(),
            Fast => new FastTilesPack(),
            Imbalance => new ImbalanceTilesPack(),
            AllGold => new AllGoldTilesPack(),
            Testing => new TestingTilesPack(),
            _ => new ExtendedTilesPack()
        };
    
    public static List<string> GetAll(bool testingTilesPack = false)
    {
        List<string> packs = [Extended, Basic, BasicExpansion, TreasuryIsland, Fast, Imbalance];

        // тестовый набор отдаем последним в списке
        if (testingTilesPack)
        {
            packs.Add(Testing);
        }

        return packs;
    }
}
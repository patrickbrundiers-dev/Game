using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>The economy of a country in the running simulation. Goods are numbered as in <see cref="Catalog"/>.</summary>
internal sealed class CountryEconomy(int goods)
{
    public int FormedDivisions { get; set; }

    public EconomyMode Mode { get; set; }

    public GameTime? ModeSince { get; set; }

    public int ConstructionPercent { get; set; } = 50;

    /// <summary>Thousandths, like the goods.</summary>
    public long Money { get; set; }

    public long Fallen { get; set; }

    public bool LacksFuel { get; set; }

    public List<ProductionItem> Queue { get; } = [];

    public List<ConstructionItem> Construction { get; } = [];

    public long[] Stock { get; } = new long[goods];

    /// <summary>Daily need, averaged over about ten days.</summary>
    public long[] Usage { get; } = new long[goods];

    public bool[] MayImport { get; } = [.. Enumerable.Repeat(true, goods)];

    public bool[] MayExport { get; } = [.. Enumerable.Repeat(true, goods)];

    /// <summary>Bought and sold on the last day. Only for display, so it is not saved.</summary>
    public long[] Trade { get; } = new long[goods];

    /// <summary>Only for display, so it is not saved.</summary>
    public BudgetInfo Budget { get; set; }

    /// <summary>Only for display, so it is not saved.</summary>
    public int? Shortage { get; set; }
}

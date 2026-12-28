using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>The economy of a country in the running simulation. Goods are numbered as in <see cref="Catalog"/>.</summary>
internal sealed class CountryEconomy(int goods)
{
    public const int DefaultModernisation = 15;

    /// <summary>The highest level of voluntary expenses.</summary>
    public const int FullLevel = 100_000;

    public int FormedDivisions { get; set; }

    public EconomyMode Mode { get; set; }

    public GameTime? ModeSince { get; set; }

    public int ConstructionPercent { get; set; } = 50;

    /// <summary>Thousandths, like the goods.</summary>
    public long Money { get; set; }

    public long Fallen { get; set; }

    /// <summary>Those of them who are still counted as inhabitants.</summary>
    public long Mourned { get; set; }

    public Spending Spending { get; set; }

    /// <summary>Debts and crisis. Whoever changes the crisis has to call <see cref="IndustryMap.Forget"/>.</summary>
    public Finances Finances { get; set; }

    public bool LacksFuel { get; set; }

    public int ModernisationPercent { get; set; } = DefaultModernisation;

    /// <summary>What is done for the next division that gets new equipment, in the steps of its new type.</summary>
    public long ModernisationWork { get; set; }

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

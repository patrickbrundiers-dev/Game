namespace WorldDominion.Contracts;

/// <summary>How much of a country's industry works for the state.</summary>
public enum EconomyMode
{
    /// <summary>Most factories supply the population and earn money.</summary>
    Peace,

    /// <summary>The state builds up its army and industry.</summary>
    Rearmament,

    /// <summary>Everything serves the war. Only possible while there is one.</summary>
    War,
}

/// <summary>A quantity of a good.</summary>
/// <param name="Good">The good.</param>
/// <param name="Amount">Whole units.</param>
public sealed record GoodAmount(GoodId Good, int Amount);

/// <summary>Unchanging facts about a raw material or a manufactured good.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Price">Money per unit in foreign trade, or 0 if it is not traded.</param>
/// <param name="Work">Work to make one unit, in thousandths of a factory day.</param>
/// <param name="Inputs">What one unit is made of. Raw materials have no inputs, they come from the ground.</param>
public sealed record GoodDefinition(GoodId Id, string Name, int Price, int Work, IReadOnlyList<GoodAmount> Inputs)
{
    /// <summary>Whether it comes from deposits and not from factories.</summary>
    public bool IsRaw => Inputs.Count == 0;
}

/// <summary>Economy of a country, ready for display. Work, money and goods are counted in thousandths.</summary>
/// <param name="Industry">Factories in all provinces it holds.</param>
/// <param name="Mode">How much of the industry works for the state.</param>
/// <param name="NextModeChange">Earliest time for the next change of the mode.</param>
/// <param name="DailyOutput">Work per day that the state has at its disposal.</param>
/// <param name="DailyUpkeep">Part of it that the existing divisions need, including the work in their equipment.</param>
/// <param name="ConstructionPercent">Share of construction when divisions are waiting as well.</param>
/// <param name="Money">What the treasury holds.</param>
/// <param name="Budget">Income and expenses of the last day.</param>
/// <param name="Population">Inhabitants of its provinces in thousands, without those that others occupy.</param>
/// <param name="Growth">How it grows now: new inhabitants for 100,000 per year, without losses in war.</param>
/// <param name="Recruits">Soldiers that can still be called up.</param>
/// <param name="LacksFuel">Whether divisions fight at half power because their daily needs are not met.</param>
/// <param name="Shortage">The raw material that held up the factories on the last day, if any.</param>
/// <param name="ModernisationPercent">Share of the work that goes into new equipment for old divisions.</param>
/// <param name="Outdated">Divisions that wait for new equipment.</param>
/// <param name="Social">What the state spends on its people.</param>
/// <param name="Science">What it spends on science.</param>
/// <param name="Queue">Divisions in production, the current one first.</param>
/// <param name="Construction">Factories being built, the current one first.</param>
/// <param name="Goods">All goods in the order of the scenario.</param>
/// <param name="Finance">Debts and crisis, or null if the scenario has no rules for them.</param>
public sealed record EconomyInfo(
    int Industry,
    EconomyMode Mode,
    GameTime NextModeChange,
    long DailyOutput,
    long DailyUpkeep,
    int ConstructionPercent,
    long Money,
    BudgetInfo Budget,
    long Population,
    int Growth,
    long Recruits,
    bool LacksFuel,
    GoodId? Shortage,
    int ModernisationPercent,
    int Outdated,
    SpendingInfo Social,
    SpendingInfo Science,
    IReadOnlyList<ProductionItem> Queue,
    IReadOnlyList<ConstructionItem> Construction,
    IReadOnlyList<GoodInfo> Goods,
    FinanceInfo? Finance = null);

/// <summary>Income and expenses of one day, in thousandths.</summary>
/// <param name="Taxes">Income from factories that work for the population.</param>
/// <param name="Exports">Income from goods sold abroad.</param>
/// <param name="Imports">Expenses for goods bought abroad.</param>
/// <param name="Pay">Expenses for soldiers.</param>
/// <param name="Social">Expenses for the people.</param>
/// <param name="Science">Expenses for science.</param>
/// <param name="Reparations">What losers of wars and dependent countries pay to the country, less what it pays itself.</param>
/// <param name="Interest">Interest on its debts.</param>
/// <param name="CrisisPolicy">What savings in a crisis bring, or what public works cost if it is negative.</param>
/// <param name="Loans">What the country borrowed by itself, or paid back if it is negative.</param>
/// <param name="DomesticPolicy">What the government spends to stay in power.</param>
/// <param name="Support">Money that other countries send for a war, less what the country sends itself.</param>
public readonly record struct BudgetInfo(
    long Taxes, long Exports, long Imports, long Pay, long Social, long Science, long Reparations = 0, long Interest = 0, long CrisisPolicy = 0, long Loans = 0,
    long DomesticPolicy = 0, long Support = 0)
{
    /// <summary>What the country earns or loses, without loans.</summary>
    public long Balance => Taxes + Exports - Imports - Pay - Social - Science + Reparations - Interest + CrisisPolicy - DomesticPolicy + Support;
}

/// <summary>A voluntary expense of the state.</summary>
/// <param name="Percent">The part of the income that it is meant to get.</param>
/// <param name="LevelPercent">What has come of it. It follows the money within some months.</param>
/// <param name="Effect">What it brings now: inhabitants for 100,000 per year, or percent of research.</param>
public readonly record struct SpendingInfo(int Percent, int LevelPercent, int Effect);

/// <summary>What a country has of a good, in thousandths of a unit.</summary>
/// <param name="Definition">The good.</param>
/// <param name="Stock">In its stores.</param>
/// <param name="Extraction">What its deposits give per day.</param>
/// <param name="Usage">What it needs per day, averaged over the last days.</param>
/// <param name="Trade">Bought (positive) or sold (negative) on the last day.</param>
/// <param name="MayImport">Whether it buys the good when it runs low.</param>
/// <param name="MayExport">Whether it sells what it does not need.</param>
public sealed record GoodInfo(
    GoodDefinition Definition, long Stock, long Extraction, long Usage, long Trade, bool MayImport, bool MayExport);

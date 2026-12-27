namespace WorldDominion.Contracts;

/// <summary>Current facts about a country, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="ProvinceCount">Number of provinces it owns now.</param>
/// <param name="AreaSquareKilometres">Total area of these provinces.</param>
/// <param name="DivisionCount">Number of its divisions.</param>
/// <param name="Enemies">The countries it is at war with, sorted by ID.</param>
/// <param name="SurrenderPercent">How close it is to giving up. At 100 it does.</param>
/// <param name="Economy">Its industry and production.</param>
/// <param name="Treaties">Its treaties, sorted.</param>
public sealed record CountryInfo(
    CountryDefinition Definition,
    int ProvinceCount,
    long AreaSquareKilometres,
    int DivisionCount,
    IReadOnlyList<CountryId> Enemies,
    int SurrenderPercent,
    EconomyInfo Economy,
    IReadOnlyList<Treaty> Treaties);

/// <summary>Industry and production of a country. Work is counted in thousandths of a factory day.</summary>
/// <param name="Industry">Factories in all provinces it holds.</param>
/// <param name="DailyOutput">Work done per day.</param>
/// <param name="DailyUpkeep">Work per day that the existing divisions need.</param>
/// <param name="Queue">Divisions in production, the current one first.</param>
public sealed record EconomyInfo(int Industry, long DailyOutput, long DailyUpkeep, IReadOnlyList<ProductionItem> Queue);

/// <summary>Current facts about a province, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="Owner">Current owner.</param>
/// <param name="Controller">Whose troops hold it.</param>
public sealed record ProvinceInfo(ProvinceDefinition Definition, CountryId Owner, CountryId Controller);

/// <summary>What separates the two sides of a line on the map.</summary>
public enum BorderKind
{
    /// <summary>Land and water.</summary>
    Coast,

    /// <summary>Two provinces of the same country.</summary>
    Province,

    /// <summary>Two countries.</summary>
    Country,
}

/// <summary>A straight piece of a border.</summary>
/// <param name="From">One end.</param>
/// <param name="To">The other end.</param>
/// <param name="Kind">What it separates.</param>
public readonly record struct BorderSegment(GeoPoint From, GeoPoint To, BorderKind Kind);

namespace WorldDominion.Contracts;

/// <summary>Current facts about a country, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="ProvinceCount">Number of provinces it owns now.</param>
/// <param name="AreaSquareKilometres">Total area of these provinces.</param>
public sealed record CountryInfo(CountryDefinition Definition, int ProvinceCount, long AreaSquareKilometres);

/// <summary>Current facts about a province, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="Owner">Current owner.</param>
public sealed record ProvinceInfo(ProvinceDefinition Definition, CountryId Owner);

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

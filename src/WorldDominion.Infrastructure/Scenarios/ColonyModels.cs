using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>A country that does not exist at the start as it is written in scenario files. See <see cref="ColonyDefinition"/>.</summary>
/// <param name="Country">The country.</param>
/// <param name="From">When its movement begins, as yyyy-MM-dd.</param>
/// <param name="Until">When a usual colonial power would let it go, as yyyy-MM-dd.</param>
/// <param name="Provinces">Its homeland.</param>
public sealed record ColonyModel(string Country, string From, string Until, IReadOnlyList<string> Provinces)
{
    /// <summary>Translates it for the simulation.</summary>
    /// <exception cref="FormatException">A date is not one.</exception>
    public ColonyDefinition ToDefinition() => new(
        new(Country), WorldDataFile.ParseDate(From), WorldDataFile.ParseDate(Until), [.. Provinces.Select(province => new ProvinceId(province)).Order()]);

    /// <summary>Prepares it for a file.</summary>
    public static ColonyModel Create(ColonyDefinition colony)
    {
        ArgumentNullException.ThrowIfNull(colony);
        return new(
            colony.Country.Value, WorldDataFile.FormatDate(colony.From), WorldDataFile.FormatDate(colony.Until),
            [.. colony.Provinces.Select(province => province.Value)]);
    }
}

/// <summary>A country that depends on another one at the start as it is written in scenario files. See <see cref="DependencyDefinition"/>.</summary>
/// <param name="Subject">The dependent country.</param>
/// <param name="Overlord">The country on which it depends.</param>
/// <param name="Autonomy">How much it decides itself, in thousandths.</param>
public sealed record DependencyModel(string Subject, string Overlord, int Autonomy)
{
    /// <summary>Translates it for the simulation.</summary>
    public DependencyDefinition ToDefinition() => new(new(Subject), new(Overlord), Autonomy);
}

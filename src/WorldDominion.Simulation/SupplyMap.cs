using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// How well each province is supplied. Supplies come from a country's own industrial provinces, its capital and, less of them, from its
/// own harbours. They travel only through provinces it holds. The result follows from the map alone and is therefore not saved.
/// </summary>
internal sealed class SupplyMap(WorldState world, ProvinceGraph graph)
{
    private const int FullUpTo = 300;
    private const int LeastFrom = 1100;
    private const int LeastPercent = 20;

    /// <summary>A harbour without industry supplies like a factory at this distance.</summary>
    private const int HarbourDistance = 700;

    private readonly Dictionary<CountryId, int[]> _percent = [];

    public int Get(CountryId country, int province)
    {
        if (!_percent.TryGetValue(country, out var percent))
        {
            percent = Calculate(country);
            _percent.Add(country, percent);
        }

        return percent[province];
    }

    /// <summary>Must be called when a province of the country changes hands.</summary>
    public void Forget(CountryId country) => _percent.Remove(country);

    private int[] Calculate(CountryId country)
    {
        var sources = new List<(int Province, int Distance)>();
        var capital = world.IndexOf(world.GetCountry(country).CapitalProvince);
        for (var province = 0; province < world.Provinces.Count; province++)
        {
            if (world.GetOwner(province) == country && world.GetController(province) == country)
            {
                if (world.Provinces[province].Industry > 0 || province == capital)
                {
                    sources.Add((province, 0));
                }
                else if (graph.IsCoastal(province))
                {
                    sources.Add((province, HarbourDistance));
                }
            }
        }

        var distances = graph.GetDistances(sources, province => world.GetController(province) == country);
        return [.. distances.Select(ToPercent)];
    }

    private static int ToPercent(int distance) => distance switch
    {
        int.MaxValue => 0,
        <= FullUpTo => 100,
        >= LeastFrom => LeastPercent,
        _ => 100 - ((100 - LeastPercent) * (distance - FullUpTo) / (LeastFrom - FullUpTo)),
    };
}

using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// How well each province is supplied. Supplies come from the industrial provinces of a country and its allies, its capital and, less
/// of them, from harbours that ships from there can reach. On land they travel only through provinces that this side holds,
/// and at sea only through zones that are not closed to it. The result follows from the map and the fleets and is therefore not saved.
/// </summary>
internal sealed class SupplyMap(WorldState world, ProvinceGraph graph, Diplomacy relations, Func<SeaMap> seas)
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

    /// <summary>Must be called when a province of the country changes hands or a sea zone is closed to it.</summary>
    public void Forget(CountryId country) => _percent.Remove(country);

    public void Clear() => _percent.Clear();

    private int[] Calculate(CountryId country)
    {
        var sources = new List<(int Province, int Distance)>();
        var own = world.IndexOf(country);
        var capital = world.IndexOf(world.GetCountry(country).CapitalProvince);
        for (var province = 0; province < world.Provinces.Count; province++)
        {
            if (world.GetOwner(province) == world.GetController(province) && IsFriendly(province)
                && (world.GetIndustry(province) > 0 || province == capital))
            {
                sources.Add((province, 0));
            }
        }

        var distances = graph.GetDistances(sources, IsFriendly);
        var ports = 0UL;
        for (var province = 0; province < distances.Length; province++)
        {
            foreach (var zone in distances[province] < int.MaxValue ? graph.GetSeas(province) : [])
            {
                ports |= 1UL << zone;
            }
        }

        // Ships take supplies to every harbour of this side that they can reach.
        var reached = ports == 0 ? 0 : seas().ReachOf(own, ports);
        if (reached != 0)
        {
            sources.AddRange(Enumerable.Range(0, distances.Length)
                .Where(province => distances[province] > HarbourDistance && IsFriendly(province)
                    && graph.GetSeas(province).Any(zone => (reached & (1UL << zone)) != 0))
                .Select(province => (province, HarbourDistance)));
            distances = graph.GetDistances(sources, IsFriendly);
        }

        return [.. distances.Select(ToPercent)];

        bool IsFriendly(int province)
        {
            var controller = world.GetControllerIndex(province);
            return controller == own || relations.IsAllied(own, controller);
        }
    }

    private static int ToPercent(int distance) => distance switch
    {
        int.MaxValue => 0,
        <= FullUpTo => 100,
        >= LeastFrom => LeastPercent,
        _ => 100 - ((100 - LeastPercent) * (distance - FullUpTo) / (LeastFrom - FullUpTo)),
    };
}

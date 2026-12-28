using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>What the provinces of a country yield.</summary>
/// <param name="Provinces">How many it holds.</param>
/// <param name="Industry">Factories.</param>
/// <param name="Output">Work per day in thousandths of a factory day.</param>
/// <param name="Extraction">Raw materials per day in thousandths.</param>
/// <param name="Population">Thousands of inhabitants, without occupied provinces.</param>
/// <param name="Ports">The sea zones at its coasts, as the bits of a number.</param>
/// <param name="CoastalIndustry">Factories in its own provinces at the coast.</param>
/// <param name="Neighbours">Countries with a common border, by number.</param>
internal sealed record CountryIndustry(
    int Provinces, int Industry, long Output, long[] Extraction, long Population, ulong Ports, int CoastalIndustry, bool[] Neighbours);

/// <summary>Adds up all provinces by the country that holds them. The result follows from the map and is therefore not saved.</summary>
internal sealed class IndustryMap(
    WorldState world, ProvinceGraph graph, Catalog catalog, IReadOnlyList<CountryResearch> research, IReadOnlyList<CountryEconomy> economies,
    IReadOnlyList<CountryPolitics?> politics, NuclearBook nuclear)
{
    /// <summary>Factories and mines in an occupied province yield less.</summary>
    private const int OccupiedPercent = 40;

    /// <summary>After the surrender they yield more, but never as much as at home.</summary>
    private const int ConqueredPercent = 60;

    private readonly long[]?[] _deposits = [.. world.Provinces.Select(
        province => province.Deposits.Count == 0 ? null : catalog.ToAmounts(province.Deposits))];

    private CountryIndustry[]? _countries;

    public CountryIndustry this[int country] => (_countries ??= Calculate())[country];

    /// <summary>Must be called when a province changes hands or gets a factory or damage, when the inhabitants are counted, when a country learns a technology, and when a crisis, the satisfaction or the government changes.</summary>
    public void Forget() => _countries = null;

    private CountryIndustry[] Calculate()
    {
        var countries = world.Countries.Count;
        var (industry, output, population) = (new int[countries], new long[countries], new long[countries]);
        var (ports, coastal, provinces) = (new ulong[countries], new int[countries], new int[countries]);
        var extraction = world.Countries.Select(_ => new long[catalog.Goods.Count]).ToArray();
        var neighbours = world.Countries.Select(_ => new bool[countries]).ToArray();
        for (var province = 0; province < world.Provinces.Count; province++)
        {
            var holder = world.GetControllerIndex(province);
            var isOwn = world.GetOwnerIndex(province) == holder;
            var percent = !isOwn ? OccupiedPercent : world.GetHomeIndex(province) == holder ? 100 : ConqueredPercent;
            var factories = world.GetIndustry(province);
            provinces[holder]++;
            industry[holder] += factories;
            output[holder] += (long)factories * (Catalog.Unit - world.GetDamage(province)) * percent / 100;
            population[holder] += isOwn ? world.GetPopulation(province) : 0;
            foreach (var zone in graph.GetSeas(province))
            {
                ports[holder] |= 1UL << zone;
            }

            coastal[holder] += isOwn && graph.IsCoastal(province) ? factories : 0;
            if (_deposits[province] is { } deposits)
            {
                for (var good = 0; good < deposits.Length; good++)
                {
                    extraction[holder][good] += deposits[good] * percent / 100;
                }
            }

            foreach (var link in graph.GetNeighbours(province))
            {
                neighbours[holder][world.GetControllerIndex(link.Province)] = true;
            }
        }

        for (var country = 0; country < countries; country++)
        {
            output[country] = output[country] * research[country].GetPercent(ResearchEffectKind.Industry) / 100
                * FinanceSystem.GetOutput(catalog.Finance, economies[country]) / Catalog.Unit
                * PoliticsRulebook.GetOutput(catalog.Politics, politics[country]) / Catalog.Unit
                * nuclear.Output / Catalog.Unit;
            var yield = research[country].GetPercent(ResearchEffectKind.Extraction);
            for (var good = 0; good < catalog.Goods.Count; good++)
            {
                extraction[country][good] = extraction[country][good] * yield / 100;
            }
        }

        return [.. Enumerable.Range(0, countries).Select(i =>
            new CountryIndustry(provinces[i], industry[i], output[i], extraction[i], population[i] / 1000 / Catalog.Unit, ports[i], coastal[i], neighbours[i]))];
    }
}

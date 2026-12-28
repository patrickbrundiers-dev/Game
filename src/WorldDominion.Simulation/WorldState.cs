using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// The world as it is now. Lists are sorted by ID, so that every pass over them has the same order.
/// </summary>
public sealed class WorldState
{
    /// <summary>Factories that fit into a province that had none at the start.</summary>
    private const int EmptyProvinceRoom = 2;

    /// <summary>So many new inhabitants, in thousandths, make room for a factory where there is no industry yet.</summary>
    private const long PeoplePerNewFactory = 5_000_000L * Catalog.Unit;

    private readonly Dictionary<ProvinceId, int> _provinceIndex;
    private readonly Dictionary<CountryId, int> _countryIndex;
    private readonly int[] _ownerIndex;
    private readonly int[] _controllerIndex;
    private readonly int[] _homeIndex;
    private readonly int[] _peopleIndex;
    private readonly GameTime?[] _founded;
    private readonly int[] _industry;
    private readonly int[] _damage;
    private readonly int[] _fortification;
    private readonly long[] _population;

    /// <summary>Creates the world at the start of a scenario.</summary>
    /// <exception cref="ArgumentException">A province has no owner at the start, or its owner is unknown.</exception>
    public WorldState(WorldData data)
        : this(data, GetOwnersAtStart(data))
    {
    }

    /// <summary>Creates the world with the given owners.</summary>
    /// <exception cref="ArgumentException">A province has no owner, or its owner is unknown.</exception>
    public WorldState(WorldData data, IEnumerable<ProvinceOwner> owners)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(owners);
        Countries = [.. data.Countries.OrderBy(country => country.Id)];
        Provinces = [.. data.Provinces.OrderBy(province => province.Id)];
        Seas = data.Seas;
        Straits = data.Straits;
        _countryIndex = Countries.Select((country, index) => (country.Id, index)).ToDictionary(x => x.Id, x => x.index);
        _provinceIndex = Provinces.Select((province, index) => (province.Id, index)).ToDictionary(x => x.Id, x => x.index);

        _industry = [.. Provinces.Select(province => province.Industry)];
        _damage = new int[Provinces.Count];
        _fortification = [.. Provinces.Select(province => province.Fortification)];
        _population = [.. Provinces.Select(GetPopulationAtStart)];
        _ownerIndex = new int[Provinces.Count];
        _controllerIndex = new int[Provinces.Count];
        Array.Fill(_ownerIndex, -1);
        foreach (var entry in owners)
        {
            var province = IndexOf(entry.Province);
            _ownerIndex[province] = Find(entry.Country);
            _controllerIndex[province] = Find(entry.Controller);

            int Find(CountryId id) => _countryIndex.TryGetValue(id, out var country)
                ? country
                : throw new ArgumentException($"{entry.Province} belongs to unknown country {id}.", nameof(owners));
        }

        // The last entry counts, so that whoever gets a province by a plan is at home there from the start.
        _homeIndex = [.. _ownerIndex];
        foreach (var entry in data.Ownerships.OrderBy(entry => entry.ValidFrom))
        {
            _homeIndex[IndexOf(entry.Province)] = IndexOf(entry.Country);
        }

        // Until a colony becomes a country, its provinces count as a homeland of whoever owns them by the scenario.
        _founded = new GameTime?[Countries.Count];
        _peopleIndex = [.. _homeIndex];
        var colonies = new ColonyDefinition?[Countries.Count];
        foreach (var colony in data.Colonies ?? [])
        {
            colonies[IndexOf(colony.Country)] = colony;
            foreach (var province in colony.Provinces)
            {
                _peopleIndex[IndexOf(province)] = IndexOf(colony.Country);
            }
        }

        Colonies = colonies;

        var ownerless = Array.IndexOf(_ownerIndex, -1);
        if (ownerless >= 0)
        {
            throw new ArgumentException($"{Provinces[ownerless].Id} has no owner.", nameof(owners));
        }
    }

    /// <summary>The owner of every province when the scenario begins, sorted by province.</summary>
    public static IReadOnlyList<ProvinceOwner> GetOwnersAtStart(WorldData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return [.. data.Ownerships.Where(entry => entry.ValidFrom <= data.StartTime)
            .GroupBy(entry => entry.Province)
            .OrderBy(group => group.Key)
            .Select(group => new ProvinceOwner(group.Key, group.MaxBy(entry => entry.ValidFrom)!.Country))];
    }

    /// <summary>All countries, sorted by ID.</summary>
    public IReadOnlyList<CountryDefinition> Countries { get; }

    /// <summary>All provinces, sorted by ID.</summary>
    public IReadOnlyList<ProvinceDefinition> Provinces { get; }

    /// <summary>All sea zones, in the order of the scenario.</summary>
    public IReadOnlyList<SeaZoneDefinition> Seas { get; }

    /// <summary>The plan for every country that can come into being during the game, by the number of the country. All others have none.</summary>
    internal IReadOnlyList<ColonyDefinition?> Colonies { get; }

    /// <summary>Links between sea zones that somebody on land controls.</summary>
    public IReadOnlyList<StraitDefinition> Straits { get; }

    /// <summary>Looks up a country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public CountryDefinition GetCountry(CountryId id) => _countryIndex.TryGetValue(id, out var index)
        ? Countries[index]
        : throw new ArgumentException($"Unknown country {id}.", nameof(id));

    /// <summary>Looks up a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public ProvinceDefinition GetProvince(ProvinceId id) => Provinces[IndexOf(id)];

    /// <summary>The current owner of a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public CountryId GetOwner(ProvinceId id) => Countries[_ownerIndex[IndexOf(id)]].Id;

    /// <summary>Whose troops hold a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public CountryId GetController(ProvinceId id) => GetController(IndexOf(id));

    /// <summary>The number of factories in a province now.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public int GetIndustry(ProvinceId id) => GetIndustry(IndexOf(id));

    /// <summary>How much of the factories in a province stands still after attacks from the air, in thousandths.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public int GetDamage(ProvinceId id) => GetDamage(IndexOf(id));

    /// <summary>The inhabitants of a province now.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public long GetPopulation(ProvinceId id) => GetPopulation(IndexOf(id)) / Catalog.Unit;

    /// <summary>The number of factories a province has room for.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public int GetMaxIndustry(ProvinceId id) => GetMaxIndustry(IndexOf(id));

    /// <summary>The provinces a country owns now, sorted by ID.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public IEnumerable<ProvinceDefinition> GetProvincesOf(CountryId id)
    {
        var owner = _countryIndex.TryGetValue(id, out var index)
            ? index
            : throw new ArgumentException($"Unknown country {id}.", nameof(id));
        return Provinces.Where((_, province) => _ownerIndex[province] == owner);
    }

    private static long GetPopulationAtStart(ProvinceDefinition province) => province.Population * 1000L * Catalog.Unit;

    /// <summary>The current owner of the province with this number.</summary>
    internal CountryId GetOwner(int province) => Countries[_ownerIndex[province]].Id;

    /// <summary>Who holds the province with this number.</summary>
    internal CountryId GetController(int province) => Countries[_controllerIndex[province]].Id;

    /// <summary>The number of the country that holds a province. Countries are numbered in the order of their IDs.</summary>
    internal int GetControllerIndex(int province) => _controllerIndex[province];

    internal int GetOwnerIndex(int province) => _ownerIndex[province];

    /// <summary>The number of the country whose homeland a province is, according to the scenario.</summary>
    internal int GetHomeIndex(int province) => _homeIndex[province];

    /// <summary>Whether a province is part of the homeland of a country, or would be if it existed.</summary>
    internal bool IsHomeOf(int province, int country) => _homeIndex[province] == country || _peopleIndex[province] == country;

    /// <summary>When a former colony became a country, or null if it never did.</summary>
    internal GameTime? GetFounded(int country) => _founded[country];

    /// <summary>Whether a country is still nothing but a wish of the people in a colony.</summary>
    internal bool IsColony(int country) => Colonies[country] is not null && _founded[country] is null;

    /// <summary>Makes a former colony a country with a homeland of its own.</summary>
    internal void Found(int country, GameTime since)
    {
        _founded[country] = since;
        for (var province = 0; province < _homeIndex.Length; province++)
        {
            if (_peopleIndex[province] == country)
            {
                _homeIndex[province] = country;
            }
        }
    }

    internal int GetIndustry(int province) => _industry[province];

    internal int GetDamage(int province) => _damage[province];

    internal void SetDamage(int province, int permille) => _damage[province] = permille;

    /// <summary>The level of the fortifications in a province.</summary>
    internal int GetFortification(int province) => _fortification[province];

    internal void SetFortification(int province, int level) => _fortification[province] = level;

    /// <summary>The inhabitants in thousandths of a person.</summary>
    internal long GetPopulation(int province) => _population[province];

    internal void SetPopulation(int province, long count) => _population[province] = count;

    /// <summary>Industry grows best where there is some already. More inhabitants bring room for more, but fewer do not take any away.</summary>
    internal int GetMaxIndustry(int province)
    {
        var (atStart, start) = (Provinces[province].Industry, GetPopulationAtStart(Provinces[province]));
        var more = Math.Max(0, _population[province] - start);
        var room = (atStart * 2) + EmptyProvinceRoom
            + (start == 0 ? 0 : (int)(atStart * more / start))
            + (int)(more / PeoplePerNewFactory);

        // Factories stay when the people who made room for them have become fewer.
        return Math.Max(room, _industry[province]);
    }

    internal void SetIndustry(int province, int factories) => _industry[province] = factories;

    internal int IndexOf(CountryId country) => _countryIndex[country];

    internal void SetOwner(int province, CountryId country) => _ownerIndex[province] = _countryIndex[country];

    internal void SetController(int province, CountryId country) => _controllerIndex[province] = _countryIndex[country];

    internal bool Exists(CountryId country) => _countryIndex.ContainsKey(country);

    /// <summary>Provinces are numbered in the order of their IDs.</summary>
    internal bool TryGetIndex(ProvinceId id, out int index) => _provinceIndex.TryGetValue(id, out index);

    /// <summary>The number of a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    internal int IndexOf(ProvinceId id) => _provinceIndex.TryGetValue(id, out var index)
        ? index
        : throw new ArgumentException($"Unknown province {id}.", nameof(id));
}

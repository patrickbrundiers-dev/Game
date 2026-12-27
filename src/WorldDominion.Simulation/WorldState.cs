using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// The world as it is now. Lists are sorted by ID, so that every pass over them has the same order.
/// </summary>
public sealed class WorldState
{
    private readonly Dictionary<ProvinceId, int> _provinceIndex;
    private readonly Dictionary<CountryId, int> _countryIndex;
    private readonly int[] _ownerIndex;

    /// <summary>Creates the world at the start of a scenario.</summary>
    /// <exception cref="ArgumentException">A province has no owner at the start, or its owner is unknown.</exception>
    public WorldState(WorldData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        Countries = [.. data.Countries.OrderBy(country => country.Id)];
        Provinces = [.. data.Provinces.OrderBy(province => province.Id)];
        _countryIndex = Countries.Select((country, index) => (country.Id, index)).ToDictionary(x => x.Id, x => x.index);
        _provinceIndex = Provinces.Select((province, index) => (province.Id, index)).ToDictionary(x => x.Id, x => x.index);

        _ownerIndex = new int[Provinces.Count];
        Array.Fill(_ownerIndex, -1);
        foreach (var entry in data.Ownerships.Where(entry => entry.ValidFrom <= data.StartTime).OrderBy(entry => entry.ValidFrom))
        {
            _ownerIndex[IndexOf(entry.Province)] = _countryIndex.TryGetValue(entry.Country, out var owner)
                ? owner
                : throw new ArgumentException($"{entry.Province} belongs to unknown country {entry.Country}.", nameof(data));
        }

        var ownerless = Array.IndexOf(_ownerIndex, -1);
        if (ownerless >= 0)
        {
            throw new ArgumentException($"{Provinces[ownerless].Id} has no owner at the start.", nameof(data));
        }
    }

    /// <summary>All countries, sorted by ID.</summary>
    public IReadOnlyList<CountryDefinition> Countries { get; }

    /// <summary>All provinces, sorted by ID.</summary>
    public IReadOnlyList<ProvinceDefinition> Provinces { get; }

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

    /// <summary>The provinces a country owns now, sorted by ID.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public IEnumerable<ProvinceDefinition> GetProvincesOf(CountryId id)
    {
        var owner = _countryIndex.TryGetValue(id, out var index)
            ? index
            : throw new ArgumentException($"Unknown country {id}.", nameof(id));
        return Provinces.Where((_, province) => _ownerIndex[province] == owner);
    }

    private int IndexOf(ProvinceId id) => _provinceIndex.TryGetValue(id, out var index)
        ? index
        : throw new ArgumentException($"Unknown province {id}.", nameof(id));
}

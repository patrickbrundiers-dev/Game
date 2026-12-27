using WorldDominion.Application.Map;
using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Application;

/// <summary>A running game. The presentation layer asks it for everything it shows.</summary>
public sealed class GameSession
{
    private readonly WorldState _world;
    private readonly SimulationEngine _engine;
    private readonly ProvinceLocator _locator;

    internal GameSession(int schemaVersion, WorldData data)
    {
        SchemaVersion = schemaVersion;
        ScenarioName = data.Name;
        Geometries = data.Geometries;
        Lakes = data.Lakes;
        _world = new WorldState(data);
        _engine = new SimulationEngine(data.StartTime, []);
        _locator = new ProvinceLocator(data.Geometries);
    }

    /// <summary>Version of the database schema in use.</summary>
    public int SchemaVersion { get; }

    /// <summary>Display name of the scenario.</summary>
    public string ScenarioName { get; }

    /// <summary>Current game time.</summary>
    public GameTime CurrentTime => _engine.CurrentTime;

    /// <summary>All countries, sorted by ID.</summary>
    public IReadOnlyList<CountryDefinition> Countries => _world.Countries;

    /// <summary>The shapes of all provinces, sorted by ID.</summary>
    public IReadOnlyList<ProvinceGeometry> Geometries { get; }

    /// <summary>Large lakes, for display only.</summary>
    public IReadOnlyList<MapPolygon> Lakes { get; }

    /// <summary>The province at a position, or null on water.</summary>
    public ProvinceId? FindProvince(GeoPoint point) => _locator.Find(point);

    /// <summary>Current facts about a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public ProvinceInfo GetProvince(ProvinceId id) => new(_world.GetProvince(id), _world.GetOwner(id));

    /// <summary>Current facts about a country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public CountryInfo GetCountry(CountryId id)
    {
        var definition = _world.GetCountry(id);
        var provinces = _world.GetProvincesOf(id).ToArray();
        return new CountryInfo(definition, provinces.Length, provinces.Sum(province => (long)province.AreaSquareKilometres));
    }

    /// <summary>All borders as they run now.</summary>
    public IReadOnlyList<BorderSegment> GetBorders() => BorderBuilder.Build(Geometries, _world.GetOwner);
}

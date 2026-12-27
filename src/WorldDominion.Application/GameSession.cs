using WorldDominion.Application.Map;
using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Application;

/// <summary>
/// A running game. The presentation layer asks it for everything it shows and sends it every command.
/// </summary>
public sealed class GameSession
{
    private readonly WorldData _scenario;
    private readonly GameSimulation _simulation;
    private readonly ProvinceLocator _locator;

    /// <summary>Begins a game with the first playable country. The player can then choose another one.</summary>
    /// <param name="schemaVersion">Version of the database schema in use.</param>
    /// <param name="scenario">A scenario with at least one country.</param>
    public GameSession(int schemaVersion, WorldData scenario)
        : this(
            schemaVersion,
            scenario,
            new ProvinceLocator(scenario.Geometries),
            new GameSimulation(scenario, (scenario.Countries.FirstOrDefault(country => country.Playable) ?? scenario.Countries[0]).Id))
    {
    }

    private GameSession(int schemaVersion, WorldData scenario, ProvinceLocator locator, GameSimulation simulation)
    {
        SchemaVersion = schemaVersion;
        _scenario = scenario;
        _locator = locator;
        _simulation = simulation;
    }

    /// <summary>Version of the database schema in use.</summary>
    public int SchemaVersion { get; }

    /// <summary>Display name of the scenario.</summary>
    public string ScenarioName => _scenario.Name;

    /// <summary>Pause and speed.</summary>
    public GameClock Clock { get; } = new();

    /// <summary>Current game time.</summary>
    public GameTime CurrentTime => _simulation.CurrentTime;

    /// <summary>The country of the player.</summary>
    public CountryId Player => _simulation.Player;

    /// <summary>All countries, sorted by ID.</summary>
    public IReadOnlyList<CountryDefinition> Countries => _simulation.World.Countries;

    /// <summary>The shapes of all provinces, sorted by ID.</summary>
    public IReadOnlyList<ProvinceGeometry> Geometries => _scenario.Geometries;

    /// <summary>Large lakes, for display only.</summary>
    public IReadOnlyList<MapPolygon> Lakes => _scenario.Lakes;

    /// <summary>All divisions, sorted by number.</summary>
    public IEnumerable<DivisionInfo> Divisions => _simulation.Divisions;

    /// <summary>All army groups, sorted by number.</summary>
    public IEnumerable<ArmyGroupInfo> ArmyGroups => _simulation.ArmyGroups;

    /// <summary>All battles that are being fought, sorted by province.</summary>
    public IEnumerable<BattleInfo> Battles => _simulation.Battles;

    /// <summary>All unit types, sorted by ID.</summary>
    public IReadOnlyList<UnitTypeDefinition> UnitTypes => _scenario.UnitTypes;

    /// <summary>Begins a new game in the same scenario.</summary>
    /// <exception cref="ArgumentException">The country does not exist or is not playable.</exception>
    public GameSession StartNew(CountryId player) => _simulation.World.GetCountry(player).Playable
        ? new GameSession(SchemaVersion, _scenario, _locator, new GameSimulation(_scenario, player))
        : throw new ArgumentException($"{player} is not playable.", nameof(player));

    /// <summary>Continues a saved game.</summary>
    /// <exception cref="SaveGameException">The game does not fit the scenario.</exception>
    public GameSession Continue(GameSnapshot snapshot)
    {
        try
        {
            return new GameSession(SchemaVersion, _scenario, _locator, new GameSimulation(_scenario, snapshot));
        }
        catch (ArgumentException exception)
        {
            throw new SaveGameException($"The saved game does not fit this version: {exception.Message}", exception);
        }
    }

    /// <summary>Copies the state for saving.</summary>
    public GameSnapshot CreateSnapshot() => _simulation.CreateSnapshot();

    /// <summary>Lets the game time pass that is due after the given real time.</summary>
    /// <returns>The number of hours that passed.</returns>
    public int Update(TimeSpan elapsed)
    {
        var due = Clock.Advance(elapsed);
        var passed = _simulation.Advance(due);
        if (passed < due)
        {
            // The last hour of the campaign is reached.
            Clock.SetPaused(true);
        }

        return passed;
    }

    /// <summary>Carries out a command or rejects it without changing anything.</summary>
    public CommandResult Execute(GameCommand command) => _simulation.Execute(command);

    /// <summary>Returns the events since the last call, oldest first.</summary>
    public IReadOnlyList<GameEvent> TakeEvents() => _simulation.TakeEvents();

    /// <summary>The province at a position, or null on water.</summary>
    public ProvinceId? FindProvince(GeoPoint point) => _locator.Find(point);

    /// <summary>Current facts about a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public ProvinceInfo GetProvince(ProvinceId id) => new(
        _simulation.World.GetProvince(id), _simulation.World.GetOwner(id), _simulation.World.GetController(id));

    /// <summary>Current facts about a country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public CountryInfo GetCountry(CountryId id) => _simulation.GetCountry(id);

    /// <summary>Whether two countries are at war.</summary>
    public bool IsAtWar(CountryId a, CountryId b) => _simulation.IsAtWar(a, b);

    /// <summary>All borders as they run now. Occupied provinces count for the country that holds them.</summary>
    public IReadOnlyList<BorderSegment> GetBorders() => BorderBuilder.Build(Geometries, _simulation.World.GetController);
}

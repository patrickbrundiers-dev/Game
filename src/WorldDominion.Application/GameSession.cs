using WorldDominion.Application.Map;
using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Application;

/// <summary>
/// A running game. The presentation layer asks it for everything it shows and sends it every command.
/// </summary>
public sealed class GameSession
{
    /// <summary>More choices for a common landing would only fill the screen.</summary>
    private const int MostLandingPartners = 3;

    private readonly WorldData _scenario;
    private readonly GameSimulation _simulation;
    private readonly ProvinceLocator _locator;
    private readonly BorderMap _borders;

    /// <summary>Begins a game with the first playable country. The player can then choose another one.</summary>
    /// <param name="schemaVersion">Version of the database schema in use.</param>
    /// <param name="scenario">A scenario with at least one country.</param>
    public GameSession(int schemaVersion, WorldData scenario)
        : this(
            schemaVersion,
            scenario,
            new ProvinceLocator(scenario.Geometries),
            new BorderMap(scenario.Geometries),
            new GameSimulation(scenario, (scenario.Countries.FirstOrDefault(country => country.Playable) ?? scenario.Countries[0]).Id))
    {
    }

    private GameSession(int schemaVersion, WorldData scenario, ProvinceLocator locator, BorderMap borders, GameSimulation simulation)
    {
        SchemaVersion = schemaVersion;
        _scenario = scenario;
        _locator = locator;
        _borders = borders;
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

    /// <summary>All sea zones. Where shapes overlap, the first one counts.</summary>
    public IReadOnlyList<SeaZoneDefinition> Seas => _scenario.Seas;

    /// <summary>All divisions, sorted by number.</summary>
    public IEnumerable<DivisionInfo> Divisions => _simulation.Divisions;

    /// <summary>All army groups, sorted by number.</summary>
    public IEnumerable<ArmyGroupInfo> ArmyGroups => _simulation.ArmyGroups;

    /// <summary>All battles that are being fought, sorted by province.</summary>
    public IEnumerable<BattleInfo> Battles => _simulation.Battles;

    /// <inheritdoc cref="GameSimulation.AirRaids"/>
    public IReadOnlyList<AirRaidInfo> AirRaids => _simulation.AirRaids;

    /// <summary>Every diplomatic step of the player towards a country that is possible now.</summary>
    public IEnumerable<GameCommand> GetDiplomaticOptions(CountryId target) => _simulation.GetDiplomaticOptions(target);

    /// <inheritdoc cref="GameSimulation.GetRelation"/>
    public RelationInfo GetRelation(CountryId country, CountryId other) => _simulation.GetRelation(country, other);

    /// <inheritdoc cref="GameSimulation.GetRelationsTo"/>
    public IReadOnlyList<RelationInfo> GetRelationsTo(CountryId country) => _simulation.GetRelationsTo(country);

    /// <inheritdoc cref="GameSimulation.GetRival"/>
    public CountryId? GetRival(CountryId country) => _simulation.GetRival(country);

    /// <inheritdoc cref="GameSimulation.Dependencies"/>
    public IEnumerable<Dependency> Dependencies => _simulation.Dependencies;

    /// <inheritdoc cref="GameSimulation.CheckDependency"/>
    public CommandResult CheckDependency(GameCommand command) => _simulation.CheckDependency(command);

    /// <inheritdoc cref="GameSimulation.Supports"/>
    public IEnumerable<SupportInfo> Supports => _simulation.Supports;

    /// <inheritdoc cref="GameSimulation.CheckSupport"/>
    public CommandResult CheckSupport(GameCommand command) => _simulation.CheckSupport(command);

    /// <inheritdoc cref="GameSimulation.GetFreeVolunteers"/>
    public int GetFreeVolunteers(CountryId id) => _simulation.GetFreeVolunteers(id);

    /// <summary>A division of the player that could go to another country as volunteers now, or null if there is none.
    /// Those that belong to no army group go first, and the strongest among them.</summary>
    /// <param name="recipient">Where it would fight.</param>
    /// <param name="isAir">Whether a wing of aircraft is wanted instead of troops on land.</param>
    public DivisionId? FindVolunteer(CountryId recipient, bool isAir) => Divisions
        .Where(division => division.Owner == Player && (isAir ? division.Type.IsAir : division.Type.IsLand))
        .OrderBy(division => division.ArmyGroup is not null).ThenByDescending(division => division.Strength).ThenByDescending(division => division.Attack + division.Defense).ThenBy(division => division.Id)
        .Select(division => (DivisionId?)division.Id)
        .FirstOrDefault(division => CheckSupport(new SendVolunteers(Player, division!.Value, recipient)) == CommandResult.Accepted);

    /// <inheritdoc cref="GameSimulation.WishesOfPlayer"/>
    public IEnumerable<AllyWish> WishesOfPlayer => _simulation.WishesOfPlayer;

    /// <inheritdoc cref="GameSimulation.CheckWish"/>
    public CommandResult CheckWish(GameCommand command) => _simulation.CheckWish(command);

    /// <summary>
    /// What the player can ask allies for in a province: buildings in the province of an ally, or a common landing on the
    /// coast of an enemy, with the strongest allies first.
    /// </summary>
    /// <param name="id">The province.</param>
    public IReadOnlyList<MakeWish> GetWishesFor(ProvinceId id)
    {
        var controller = GetProvince(id).Controller;
        if (controller == Player)
        {
            return [];
        }

        var allies = GetCountry(Player).Treaties.Where(treaty => treaty.Kind == TreatyKind.Alliance)
            .Select(treaty => treaty.First == Player ? treaty.Second : treaty.First).ToArray();
        IEnumerable<MakeWish> wishes = allies.Contains(controller)
            ? [new MakeWish(Player, controller, WishKind.Fortification, id), new MakeWish(Player, controller, WishKind.Factory, id)]
            : allies.OrderByDescending(ally => GetCountry(ally).DivisionCount).ThenBy(ally => ally).Select(ally => new MakeWish(Player, ally, WishKind.Landing, id));
        return [.. wishes.Where(wish => CheckWish(wish) == CommandResult.Accepted).Take(MostLandingPartners)];
    }

    /// <inheritdoc cref="GameSimulation.GetNuclear"/>
    public NuclearInfo GetNuclear(CountryId id) => _simulation.GetNuclear(id);

    /// <inheritdoc cref="GameSimulation.NuclearPowers"/>
    public IEnumerable<NuclearForce> NuclearPowers => _simulation.NuclearPowers;

    /// <inheritdoc cref="GameSimulation.NuclearWinterPercent"/>
    public int NuclearWinterPercent => _simulation.NuclearWinterPercent;

    /// <inheritdoc cref="GameSimulation.GetDeterrence"/>
    public DeterrenceInfo GetDeterrence(CountryId target, CountryId attacker) => _simulation.GetDeterrence(target, attacker);

    /// <inheritdoc cref="GameSimulation.CheckNuclear"/>
    public CommandResult CheckNuclear(GameCommand command) => _simulation.CheckNuclear(command);

    /// <inheritdoc cref="GameSimulation.GetStrikeChance"/>
    public int GetStrikeChance(CountryId country, ProvinceId province) => _simulation.GetStrikeChance(country, province);

    /// <inheritdoc cref="GameSimulation.IsColony"/>
    public bool IsColony(CountryId id) => _simulation.IsColony(id);

    /// <summary>The movement for independence in a province that belongs to the homeland of a colony, or null if there is none.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public UnrestInfo? GetMovement(ProvinceId id)
    {
        var province = GetProvince(id).Definition.Id;
        var colony = _scenario.Colonies?.FirstOrDefault(plan => plan.Provinces.Contains(province));
        return colony is null || !IsColony(colony.Country) ? null : Unrest.FirstOrDefault(entry => entry.Country == colony.Country);
    }

    /// <inheritdoc cref="GameSimulation.Unrest"/>
    public IEnumerable<UnrestInfo> Unrest => _simulation.Unrest;

    /// <summary>All proposals that wait for an answer of the player.</summary>
    public IEnumerable<DiplomaticOffer> OffersToPlayer => _simulation.OffersToPlayer;

    /// <summary>See <see cref="GameSimulation.ConferencesOfPlayer"/>.</summary>
    public IEnumerable<PeaceConference> ConferencesOfPlayer => _simulation.ConferencesOfPlayer;

    /// <summary>See <see cref="GameSimulation.EventsOfPlayer"/>.</summary>
    public IEnumerable<EventInfo> EventsOfPlayer => _simulation.EventsOfPlayer;

    /// <summary>All events of the scenario.</summary>
    public IReadOnlyList<WorldEventDefinition> Events => _scenario.Events?.All ?? [];

    /// <summary>See <see cref="GameSimulation.GetTemporaryImprovements"/>.</summary>
    public IEnumerable<TemporaryImprovement> GetTemporaryImprovements(CountryId country) => _simulation.GetTemporaryImprovements(country);

    /// <summary>See <see cref="GameSimulation.News"/>.</summary>
    public IReadOnlyList<NewsItem> News => _simulation.News;

    /// <summary>See <see cref="GameSimulation.CheckPeace"/>.</summary>
    public CommandResult CheckPeace(SettlePeace command) => _simulation.CheckPeace(command);

    /// <summary>See <see cref="GameSimulation.GetRecipients"/>.</summary>
    public IReadOnlyList<CountryId> GetRecipients(PeaceConference conference) => _simulation.GetRecipients(conference);

    /// <summary>See <see cref="GameSimulation.GetHomelands"/>.</summary>
    public IReadOnlyList<ProvinceAward> GetHomelands(PeaceConference conference) => _simulation.GetHomelands(conference);

    /// <summary>See <see cref="GameSimulation.GetArmyLimit"/>.</summary>
    public int? GetArmyLimit(CountryId country) => _simulation.GetArmyLimit(country);

    /// <summary>See <see cref="GameSimulation.CompareCountries"/>.</summary>
    public IReadOnlyList<CountryComparison> CompareCountries() => _simulation.CompareCountries();

    /// <summary>All unit types, sorted by ID.</summary>
    public IReadOnlyList<UnitTypeDefinition> UnitTypes => _scenario.UnitTypes;

    /// <summary>The technology tree, sorted by year.</summary>
    public IReadOnlyList<TechnologyDefinition> Technologies => _scenario.Technologies;

    /// <summary>Research of the player's country.</summary>
    public ResearchInfo Research => _simulation.GetResearch(Player);

    /// <summary>Research of any country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public ResearchInfo GetResearch(CountryId country) => _simulation.GetResearch(country);

    /// <summary>Whether the player can raise a unit type now.</summary>
    /// <exception cref="KeyNotFoundException">There is no such unit type.</exception>
    public bool CanRaise(UnitTypeId type) => _simulation.CanRaise(type);

    /// <summary>All work in a division and its equipment, in thousandths of a factory day.</summary>
    /// <exception cref="KeyNotFoundException">There is no such unit type.</exception>
    public long GetWork(UnitTypeId type) => _simulation.GetWork(type);

    /// <summary>All work in a factory and its materials, in thousandths of a factory day.</summary>
    public long FactoryWork => _simulation.FactoryWork;

    /// <summary>Days of work for a factory without its materials.</summary>
    public int FactoryCost => _scenario.Factory.Cost;

    /// <summary>Whether the player can order another factory in a province now.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public bool CanBuildFactory(ProvinceId id) => _simulation.CanBuildFactory(id);

    /// <summary>All work in a level of fortifications and its materials, in thousandths of a factory day.</summary>
    public long FortificationWork => _simulation.FortificationWork;

    /// <summary>Days of work for a level of fortifications without its materials. Zero if the scenario has none.</summary>
    public int FortificationCost => _scenario.Land?.Fortification.Cost ?? 0;

    /// <summary>Whether the player can order another level of fortifications in a province now.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public bool CanFortify(ProvinceId id) => _simulation.CanFortify(id);

    /// <summary>Begins a new game in the same scenario.</summary>
    /// <param name="player">The country of the player.</param>
    /// <param name="seed">Decides about everything that chance brings, or null for a game that nobody has seen before.</param>
    /// <exception cref="ArgumentException">The country does not exist or is not playable.</exception>
    public GameSession StartNew(CountryId player, long? seed = null) => _simulation.World.GetCountry(player).Playable
        ? new GameSession(SchemaVersion, _scenario, _locator, _borders, new GameSimulation(_scenario, player, seed ?? Random.Shared.NextInt64()))
        : throw new ArgumentException($"{player} is not playable.", nameof(player));

    /// <summary>Continues a saved game.</summary>
    /// <exception cref="ForeignScenarioException">The game was started in another scenario.</exception>
    /// <exception cref="SaveGameException">The game does not fit the scenario.</exception>
    public GameSession Continue(GameSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.ScenarioId != _scenario.ScenarioId)
        {
            throw new ForeignScenarioException(snapshot.ScenarioId);
        }

        try
        {
            return new GameSession(SchemaVersion, _scenario, _locator, _borders, new GameSimulation(_scenario, snapshot));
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

    /// <summary>The province at a position or else the sea zone, or null where there is neither.</summary>
    public PlaceId? FindPlace(GeoPoint point) => FindProvince(point) is { } province
        ? province
        : Seas.FirstOrDefault(zone => zone.Shapes.Any(shape => ProvinceLocator.Contains(shape, point)))?.Id;

    /// <summary>Current facts about a sea zone, as the player sees it.</summary>
    /// <exception cref="ArgumentException">There is no such zone.</exception>
    public SeaZoneInfo GetSeaZone(SeaZoneId id) => _simulation.GetSeaZone(id);

    /// <summary>Display name of a province or sea zone.</summary>
    /// <exception cref="ArgumentException">There is no such place.</exception>
    public string GetName(PlaceId place) => place.Province is { } province
        ? GetProvince(province).Definition.Name
        : GetSeaZone(place.Zone!.Value).Definition.Name;

    /// <summary>Current facts about a province.</summary>
    /// <exception cref="ArgumentException">There is no such province.</exception>
    public ProvinceInfo GetProvince(ProvinceId id) => _simulation.GetProvince(id);

    /// <summary>Current facts about a country.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public CountryInfo GetCountry(CountryId id) => _simulation.GetCountry(id);

    /// <summary>Whether two countries are at war.</summary>
    public bool IsAtWar(CountryId a, CountryId b) => _simulation.IsAtWar(a, b);

    /// <summary>The countries whose provinces touch those of a country now, sorted by ID.</summary>
    /// <exception cref="ArgumentException">There is no such country.</exception>
    public IReadOnlyList<CountryId> GetNeighbours(CountryId id) => _simulation.GetNeighbours(id);

    /// <summary>All borders as they run now. Occupied provinces count for the country that holds them.</summary>
    public IReadOnlyList<BorderSegment> GetBorders() => _borders.GetAll(_simulation.World.GetController);

    /// <summary>Only the borders between countries. Fast enough to be called whenever a province changes hands.</summary>
    public IReadOnlyList<BorderSegment> GetCountryBorders() => _borders.GetCountryBorders(_simulation.World.GetController);
}

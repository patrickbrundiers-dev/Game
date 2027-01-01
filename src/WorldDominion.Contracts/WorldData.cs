namespace WorldDominion.Contracts;

/// <summary>A city that serves as a country's capital.</summary>
/// <param name="Name">Display name.</param>
/// <param name="Longitude">Degrees east.</param>
/// <param name="Latitude">Degrees north.</param>
public sealed record CapitalDefinition(string Name, double Longitude, double Latitude);

/// <summary>Unchanging facts about a country in a scenario.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Short display name.</param>
/// <param name="OfficialName">Full name of the state.</param>
/// <param name="Government">Form of government at the start.</param>
/// <param name="Capital">Capital at the start.</param>
/// <param name="ColorRgb">Map colour as 0xRRGGBB.</param>
/// <param name="Playable">Whether the player can choose it.</param>
/// <param name="CapitalProvince">The province of the capital. New divisions appear there.</param>
/// <param name="Ai">How the computer leads it.</param>
/// <param name="Research">What it knows at the start.</param>
/// <param name="Economy">How its industry works at the start.</param>
/// <param name="Form">How its name behaves in a sentence.</param>
public sealed record CountryDefinition(
    CountryId Id,
    string Name,
    string OfficialName,
    string Government,
    CapitalDefinition Capital,
    int ColorRgb,
    bool Playable,
    ProvinceId CapitalProvince,
    AiProfile Ai,
    ResearchProfile Research,
    EconomyMode Economy = EconomyMode.Peace,
    NameForm Form = NameForm.Plain);

/// <summary>Which article the name of a country has in German. Most have none.</summary>
public enum NameForm
{
    /// <summary>None, for example "Schweden".</summary>
    Plain,

    /// <summary>"Der", for example "der Irak".</summary>
    Masculine,

    /// <summary>"Die", for example "die Schweiz".</summary>
    Feminine,

    /// <summary>"Das", for example "das Saargebiet".</summary>
    Neuter,

    /// <summary>"Die", for more than one, for example "die Niederlande".</summary>
    Plural,
}

/// <summary>How the computer leads a country.</summary>
/// <param name="Aggression">0 never begins a war. The higher up to 100, the smaller the advantage it waits for.</param>
/// <param name="ExpansionFrom">It begins no war before this time.</param>
public sealed record AiProfile(int Aggression, GameTime ExpansionFrom);

/// <summary>A country that the computer wants to conquer. It accepts more risk for it than for other wars.</summary>
/// <param name="Country">Who wants to conquer.</param>
/// <param name="Target">Whom it wants to conquer.</param>
/// <param name="From">It does not begin before this time.</param>
public sealed record WarGoal(CountryId Country, CountryId Target, GameTime From);

/// <summary>What a new factory costs.</summary>
/// <param name="Cost">Days of work for one factory, without the work in the material.</param>
/// <param name="Materials">Goods that are built in.</param>
public sealed record FactoryDefinition(int Cost, IReadOnlyList<GoodAmount> Materials);

/// <summary>Unchanging facts about a province. The owner is not part of it, because it changes over time.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="AreaSquareKilometres">Land area, rounded.</param>
/// <param name="Industry">Number of factories at the start.</param>
/// <param name="Population">Inhabitants at the start, in thousands.</param>
/// <param name="Deposits">Raw materials and what they give per day.</param>
/// <param name="Region">Tells how its population grows. Without one it stays as it is.</param>
/// <param name="Terrain">What kind of land it is. Without one it is open.</param>
/// <param name="Climate">The ground from January to December: D for dry, M for mud, S for snow. Always dry if empty.</param>
/// <param name="Fortification">The level of its fortifications at the start.</param>
/// <param name="Formerly">The province of earlier versions of the scenario that it was a part of. Saved games are brought up to date with it.</param>
public sealed record ProvinceDefinition(
    ProvinceId Id, string Name, int AreaSquareKilometres, int Industry, int Population, IReadOnlyList<GoodAmount> Deposits,
    PopulationRegionId? Region = null, TerrainId? Terrain = null, string Climate = "", int Fortification = 0,
    ProvinceId? Formerly = null);

/// <summary>Provinces whose population grows alike.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Growth">The growth in some years, sorted. In between it changes evenly, before and after them not at all.</param>
public sealed record PopulationRegion(PopulationRegionId Id, string Name, IReadOnlyList<GrowthRate> Growth);

/// <summary>How a population grows at the beginning of a year.</summary>
/// <param name="Year">The year.</param>
/// <param name="Rate">New inhabitants for 100,000 per year. Negative if they become fewer.</param>
public readonly record struct GrowthRate(int Year, int Rate);

/// <summary>
/// From <paramref name="ValidFrom"/> on, the province belongs to the country, until a later entry replaces it. Entries after the
/// start are plans: they come true only if the owner before them still holds the province in peace.
/// </summary>
/// <param name="Province">The province.</param>
/// <param name="Country">Its owner.</param>
/// <param name="ValidFrom">Start of the ownership.</param>
public sealed record ProvinceOwnership(ProvinceId Province, CountryId Country, GameTime ValidFrom);

/// <summary>A position in ten-thousandths of a degree (about 11 m). Whole numbers keep shared borders identical.</summary>
/// <param name="Longitude">Positive to the east.</param>
/// <param name="Latitude">Positive to the north.</param>
public readonly record struct GeoPoint(int Longitude, int Latitude)
{
    /// <summary>Units per degree.</summary>
    public const int UnitsPerDegree = 10_000;
}

/// <summary>One connected area. Rings are not closed: the last point differs from the first.</summary>
/// <param name="Shell">Outer boundary.</param>
/// <param name="Holes">Areas inside the shell that do not belong to it.</param>
public sealed record MapPolygon(IReadOnlyList<GeoPoint> Shell, IReadOnlyList<IReadOnlyList<GeoPoint>> Holes);

/// <summary>Shape of a province, kept apart from its gameplay data.</summary>
/// <param name="Province">The province.</param>
/// <param name="Polygons">Its areas, largest first.</param>
public sealed record ProvinceGeometry(ProvinceId Province, IReadOnlyList<MapPolygon> Polygons);

/// <summary>A part of the sea. Fleets and transports move from one to the next.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Centre">Where ships are drawn. Distances are measured from here.</param>
/// <param name="Shapes">Its areas. They may reach below the land and below zones that come earlier in the list.</param>
/// <param name="Links">The zones that ships can reach from here. Every link exists in both directions.</param>
/// <param name="Coasts">The provinces that lie at this zone.</param>
public sealed record SeaZoneDefinition(
    SeaZoneId Id,
    string Name,
    GeoPoint Centre,
    IReadOnlyList<MapPolygon> Shapes,
    IReadOnlyList<SeaZoneId> Links,
    IReadOnlyList<ProvinceId> Coasts);

/// <summary>
/// A link between two sea zones that is controlled from land. Whoever holds one of the guarding provinces, or has an ally there,
/// may pass. Enemies may not, and neutral guards let ships of countries at war pass only for trade.
/// </summary>
/// <param name="First">One of the zones.</param>
/// <param name="Second">The other zone.</param>
/// <param name="Guards">The provinces at the strait or canal.</param>
public sealed record StraitDefinition(SeaZoneId First, SeaZoneId Second, IReadOnlyList<ProvinceId> Guards);

/// <summary>Everything a scenario defines about the world. Lists are sorted by ID unless told otherwise.</summary>
/// <param name="ScenarioId">Stable ID, for example <c>scenario.world-1933</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="StartTime">Where the game begins.</param>
/// <param name="Countries">All countries.</param>
/// <param name="Provinces">All provinces.</param>
/// <param name="Ownerships">Who owns which province from when.</param>
/// <param name="Geometries">One shape per province.</param>
/// <param name="Lakes">Large lakes, for display only. They lie on top of the provinces.</param>
/// <param name="Seas">All sea zones. Where shapes overlap, the first one counts.</param>
/// <param name="Straits">Links between sea zones that somebody on land controls.</param>
/// <param name="Factory">What a new factory costs.</param>
/// <param name="Goods">All goods. Whatever a good is made of comes before it.</param>
/// <param name="UnitTypes">All unit types.</param>
/// <param name="Divisions">The divisions that exist at the start.</param>
/// <param name="Treaties">The treaties of the time, sorted by their beginning.</param>
/// <param name="Goals">What the computer's countries want to conquer, sorted by time.</param>
/// <param name="Technologies">The technology tree, sorted by year. Whatever a technology requires comes before it.</param>
/// <param name="PopulationRegions">How the population grows in peace, sorted by ID.</param>
/// <param name="Order">How countries deal with each other after these plans, or null if they have nothing but them.</param>
/// <param name="Land">What the land does to troops, or null if it makes no difference.</param>
/// <param name="Events">What can happen in the countries, or null if nothing does.</param>
/// <param name="Finance">Rules for debts and economic crises, or null if there are neither.</param>
/// <param name="Politics">Rules for domestic politics, or null if there are none.</param>
/// <param name="Colonies">Countries that can come into being in the colonies of others, sorted by country, or null if there are none.</param>
/// <param name="Dependencies">Countries that depend on others at the start, sorted by country, or null if there are none.</param>
public sealed record WorldData(
    string ScenarioId,
    string Name,
    GameTime StartTime,
    IReadOnlyList<CountryDefinition> Countries,
    IReadOnlyList<ProvinceDefinition> Provinces,
    IReadOnlyList<ProvinceOwnership> Ownerships,
    IReadOnlyList<ProvinceGeometry> Geometries,
    IReadOnlyList<MapPolygon> Lakes,
    IReadOnlyList<SeaZoneDefinition> Seas,
    IReadOnlyList<StraitDefinition> Straits,
    FactoryDefinition Factory,
    IReadOnlyList<GoodDefinition> Goods,
    IReadOnlyList<UnitTypeDefinition> UnitTypes,
    IReadOnlyList<DivisionDefinition> Divisions,
    IReadOnlyList<TreatyDefinition> Treaties,
    IReadOnlyList<WarGoal> Goals,
    IReadOnlyList<TechnologyDefinition> Technologies,
    IReadOnlyList<PopulationRegion> PopulationRegions,
    WorldOrder? Order = null,
    LandDefinition? Land = null,
    EventRules? Events = null,
    FinanceRules? Finance = null,
    PoliticsRules? Politics = null,
    IReadOnlyList<ColonyDefinition>? Colonies = null,
    IReadOnlyList<DependencyDefinition>? Dependencies = null);

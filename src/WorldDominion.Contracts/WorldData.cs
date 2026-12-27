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
public sealed record CountryDefinition(
    CountryId Id,
    string Name,
    string OfficialName,
    string Government,
    CapitalDefinition Capital,
    int ColorRgb,
    bool Playable,
    ProvinceId CapitalProvince,
    AiProfile Ai);

/// <summary>How the computer leads a country.</summary>
/// <param name="Aggression">0 never begins a war. The higher up to 100, the smaller the advantage it waits for.</param>
/// <param name="ExpansionFrom">It begins no war before this time.</param>
public sealed record AiProfile(int Aggression, GameTime ExpansionFrom);

/// <summary>A country that the computer wants to conquer. It accepts more risk for it than for other wars.</summary>
/// <param name="Country">Who wants to conquer.</param>
/// <param name="Target">Whom it wants to conquer.</param>
/// <param name="From">It does not begin before this time.</param>
public sealed record WarGoal(CountryId Country, CountryId Target, GameTime From);

/// <summary>Unchanging facts about a province. The owner is not part of it, because it changes over time.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="AreaSquareKilometres">Land area, rounded.</param>
/// <param name="Industry">Number of factories.</param>
public sealed record ProvinceDefinition(ProvinceId Id, string Name, int AreaSquareKilometres, int Industry);

/// <summary>From <paramref name="ValidFrom"/> on, the province belongs to the country, until a later entry replaces it.</summary>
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

/// <summary>Everything a scenario defines about the world. All lists are sorted by ID.</summary>
/// <param name="ScenarioId">Stable ID, for example <c>scenario.world-1936</c>.</param>
/// <param name="Name">Display name.</param>
/// <param name="StartTime">Where the game begins.</param>
/// <param name="Countries">All countries.</param>
/// <param name="Provinces">All provinces.</param>
/// <param name="Ownerships">Who owns which province from when.</param>
/// <param name="Geometries">One shape per province.</param>
/// <param name="Lakes">Large lakes, for display only. They lie on top of the provinces.</param>
/// <param name="UnitTypes">All unit types.</param>
/// <param name="Divisions">The divisions that exist at the start.</param>
/// <param name="Treaties">The treaties of the time, sorted by their beginning.</param>
/// <param name="Goals">What the computer's countries want to conquer, sorted by time.</param>
public sealed record WorldData(
    string ScenarioId,
    string Name,
    GameTime StartTime,
    IReadOnlyList<CountryDefinition> Countries,
    IReadOnlyList<ProvinceDefinition> Provinces,
    IReadOnlyList<ProvinceOwnership> Ownerships,
    IReadOnlyList<ProvinceGeometry> Geometries,
    IReadOnlyList<MapPolygon> Lakes,
    IReadOnlyList<UnitTypeDefinition> UnitTypes,
    IReadOnlyList<DivisionDefinition> Divisions,
    IReadOnlyList<TreatyDefinition> Treaties,
    IReadOnlyList<WarGoal> Goals);

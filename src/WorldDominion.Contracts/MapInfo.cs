namespace WorldDominion.Contracts;

/// <summary>Current facts about a country, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="ProvinceCount">Number of provinces it owns now.</param>
/// <param name="AreaSquareKilometres">Total area of these provinces.</param>
/// <param name="DivisionCount">Number of its divisions on land and on transports.</param>
/// <param name="WingCount">Number of its wings of aircraft.</param>
/// <param name="SquadronCount">Number of its squadrons of warships.</param>
/// <param name="Transports">How many divisions it can have at sea at once.</param>
/// <param name="FreeTransports">How many more it can send now.</param>
/// <param name="Enemies">The countries it is at war with, sorted by ID.</param>
/// <param name="SurrenderPercent">How close it is to giving up. At 100 it does.</param>
/// <param name="Economy">Its industry, goods and money.</param>
/// <param name="Treaties">Its treaties, sorted.</param>
/// <param name="Duties">What it owes after a lost war and what others owe it.</param>
/// <param name="Politics">Its domestic politics, or null if the scenario has no rules for them.</param>
public sealed record CountryInfo(
    CountryDefinition Definition,
    int ProvinceCount,
    long AreaSquareKilometres,
    int DivisionCount,
    int WingCount,
    int SquadronCount,
    int Transports,
    int FreeTransports,
    IReadOnlyList<CountryId> Enemies,
    int SurrenderPercent,
    EconomyInfo Economy,
    IReadOnlyList<Treaty> Treaties,
    IReadOnlyList<PeaceDuty> Duties,
    PoliticsInfo? Politics = null);

/// <summary>Current facts about a province, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="Owner">Current owner.</param>
/// <param name="Controller">Whose troops hold it.</param>
/// <param name="Population">Inhabitants now.</param>
/// <param name="Growth">How they grow: new inhabitants for 100,000 per year.</param>
/// <param name="Industry">Number of factories now.</param>
/// <param name="MaxIndustry">Number of factories it has room for.</param>
/// <param name="DamagePercent">How much of its factories stands still after attacks from the air.</param>
/// <param name="WingCount">Wings of aircraft that are there or on their way.</param>
/// <param name="MaxWings">Wings of aircraft that its airfields have room for.</param>
/// <param name="Terrain">What kind of land it is, or null if it makes no difference.</param>
/// <param name="Ground">What the ground is like now.</param>
/// <param name="Weather">What that does to troops, or null if nothing.</param>
/// <param name="Fortification">Level of the fortifications.</param>
/// <param name="MaxFortification">The highest level.</param>
/// <param name="AttackPenalty">Percent of their power that attackers on foot lose now, without rivers.</param>
/// <param name="Rivers">Neighbours behind a large river.</param>
/// <param name="FalloutPercent">How heavily it is contaminated after nuclear strikes.</param>
public sealed record ProvinceInfo(
    ProvinceDefinition Definition,
    CountryId Owner,
    CountryId Controller,
    long Population,
    int Growth,
    int Industry,
    int MaxIndustry,
    int DamagePercent,
    int WingCount,
    int MaxWings,
    TerrainDefinition? Terrain,
    GroundCondition Ground,
    WeatherDefinition? Weather,
    int Fortification,
    int MaxFortification,
    int AttackPenalty,
    IReadOnlyList<ProvinceId> Rivers,
    int FalloutPercent = 0);

/// <summary>Current facts about a sea zone as the player sees it, ready for display.</summary>
/// <param name="Definition">Unchanging facts.</param>
/// <param name="FriendlySquadrons">Warships of the player and allies.</param>
/// <param name="HostileSquadrons">Warships of enemies.</param>
/// <param name="IsClosed">Whether enemy warships are stronger there, so that trade and supplies cannot pass.</param>
/// <param name="ClosedLinks">Neighbouring zones that a strait closes to the player.</param>
public sealed record SeaZoneInfo(
    SeaZoneDefinition Definition, int FriendlySquadrons, int HostileSquadrons, bool IsClosed, IReadOnlyList<SeaZoneId> ClosedLinks);

/// <summary>What separates the two sides of a line on the map.</summary>
public enum BorderKind
{
    /// <summary>Land and water.</summary>
    Coast,

    /// <summary>Two provinces of the same country.</summary>
    Province,

    /// <summary>Two countries.</summary>
    Country,
}

/// <summary>A straight piece of a border.</summary>
/// <param name="From">One end.</param>
/// <param name="To">The other end.</param>
/// <param name="Kind">What it separates.</param>
public readonly record struct BorderSegment(GeoPoint From, GeoPoint To, BorderKind Kind);

namespace WorldDominion.Contracts;

/// <summary>Everything that changes during a game. Together with the scenario it describes the game completely.</summary>
/// <param name="ScenarioId">The scenario this game is based on.</param>
/// <param name="Time">Current game time.</param>
/// <param name="Player">The country of the player.</param>
/// <param name="Owners">The owner of every province, sorted by province.</param>
/// <param name="Divisions">All divisions, sorted by number.</param>
/// <param name="NextDivision">The number of the next division to be created.</param>
/// <param name="Wars">All wars, sorted.</param>
/// <param name="ArmyGroups">All army groups, sorted by number.</param>
/// <param name="NextArmyGroup">The number of the next army group to be created.</param>
/// <param name="Production">What each country produces, sorted by country. Countries without any production are left out.</param>
/// <param name="Treaties">All treaties in force, sorted.</param>
/// <param name="Offers">All proposals without an answer, sorted.</param>
public sealed record GameSnapshot(
    string ScenarioId,
    GameTime Time,
    CountryId Player,
    IReadOnlyList<ProvinceOwner> Owners,
    IReadOnlyList<DivisionSnapshot> Divisions,
    DivisionId NextDivision,
    IReadOnlyList<War> Wars,
    IReadOnlyList<ArmyGroupSnapshot> ArmyGroups,
    ArmyGroupId NextArmyGroup,
    IReadOnlyList<ProductionSnapshot> Production,
    IReadOnlyList<Treaty> Treaties,
    IReadOnlyList<DiplomaticOffer> Offers);

/// <summary>Who owns a province now, and whose troops hold it.</summary>
/// <param name="Province">The province.</param>
/// <param name="Country">Its owner under law. It changes only when a country gives up.</param>
/// <param name="Controller">Who holds it. During a war this can be an enemy of the owner.</param>
public readonly record struct ProvinceOwner(ProvinceId Province, CountryId Country, CountryId Controller)
{
    /// <summary>A province that its owner holds.</summary>
    public ProvinceOwner(ProvinceId province, CountryId country)
        : this(province, country, country)
    {
    }
}

/// <summary>Two countries at war. <paramref name="First"/> is always the smaller ID.</summary>
/// <param name="First">One side.</param>
/// <param name="Second">The other side.</param>
/// <param name="Since">When it began.</param>
public readonly record struct War(CountryId First, CountryId Second, GameTime Since);

/// <summary>An army group in the middle of a game.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Number">Number within its country.</param>
/// <param name="Order">What it does.</param>
/// <param name="Target">The country its order is directed against.</param>
public sealed record ArmyGroupSnapshot(
    ArmyGroupId Id, CountryId Owner, int Number, ArmyGroupOrder Order, CountryId? Target);

/// <summary>What a country produces.</summary>
/// <param name="Country">The country.</param>
/// <param name="FormedDivisions">How many divisions it has raised since the start. It gives the next one its name.</param>
/// <param name="Queue">Divisions in production, the current one first.</param>
public sealed record ProductionSnapshot(CountryId Country, int FormedDivisions, IReadOnlyList<ProductionItem> Queue);

/// <summary>A division in production.</summary>
/// <param name="Type">Its unit type.</param>
/// <param name="Progress">Thousandths of a factory day already spent on it.</param>
public readonly record struct ProductionItem(UnitTypeId Type, long Progress);

/// <summary>A division in the middle of a game.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">The province it is in.</param>
/// <param name="Path">The provinces still to reach, the target last.</param>
/// <param name="StageHoursLeft">Hours left in the current stage, 0 while it stands.</param>
/// <param name="Strength">See <see cref="DivisionInfo"/>.</param>
/// <param name="Organisation">See <see cref="DivisionInfo"/>.</param>
/// <param name="IsRetreating">Whether it is retreating.</param>
/// <param name="ArmyGroup">The army group that leads it, if any.</param>
public sealed record DivisionSnapshot(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeId Type,
    CountryId Owner,
    ProvinceId Location,
    IReadOnlyList<ProvinceId> Path,
    int StageHoursLeft,
    int Strength = DivisionCondition.Full,
    int Organisation = DivisionCondition.Full,
    bool IsRetreating = false,
    ArmyGroupId? ArmyGroup = null);

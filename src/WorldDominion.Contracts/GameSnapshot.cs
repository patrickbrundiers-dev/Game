namespace WorldDominion.Contracts;

/// <summary>Everything that changes during a game. Together with the scenario it describes the game completely.</summary>
/// <param name="ScenarioId">The scenario this game is based on.</param>
/// <param name="Time">Current game time.</param>
/// <param name="Player">The country of the player.</param>
/// <param name="Owners">The owner of every province, sorted by province.</param>
/// <param name="Divisions">All divisions, sorted by number.</param>
/// <param name="NextDivision">The number of the next division to be created.</param>
public sealed record GameSnapshot(
    string ScenarioId,
    GameTime Time,
    CountryId Player,
    IReadOnlyList<ProvinceOwner> Owners,
    IReadOnlyList<DivisionSnapshot> Divisions,
    DivisionId NextDivision);

/// <summary>Who owns a province now.</summary>
public readonly record struct ProvinceOwner(ProvinceId Province, CountryId Country);

/// <summary>A division in the middle of a game.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">The province it is in.</param>
/// <param name="Path">The provinces still to reach, the target last.</param>
/// <param name="StageHoursLeft">Hours left in the current stage, 0 while it stands.</param>
public sealed record DivisionSnapshot(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeId Type,
    CountryId Owner,
    ProvinceId Location,
    IReadOnlyList<ProvinceId> Path,
    int StageHoursLeft);

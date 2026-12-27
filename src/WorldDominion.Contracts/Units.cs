namespace WorldDominion.Contracts;

/// <summary>How a unit type is drawn on the map.</summary>
public enum UnitSymbol
{
    /// <summary>Soldiers on foot.</summary>
    Infantry,

    /// <summary>Soldiers trained for mountains.</summary>
    Mountain,

    /// <summary>Mounted troops.</summary>
    Cavalry,

    /// <summary>Tanks.</summary>
    Armor,
}

/// <summary>Unchanging facts about a kind of division.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Symbol">Symbol on the map.</param>
/// <param name="KilometresPerDay">Marching distance per day.</param>
public sealed record UnitTypeDefinition(UnitTypeId Id, string Name, UnitSymbol Symbol, int KilometresPerDay);

/// <summary>A division as the scenario places it.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">Where it stands. The province must belong to the same country.</param>
public sealed record DivisionDefinition(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeId Type,
    CountryId Owner,
    ProvinceId Location);

/// <summary>Current facts about a division, ready for display.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">The province it is in. It changes when a stage of the march is complete.</param>
/// <param name="Path">The provinces still to reach, the target last. Empty while it stands.</param>
/// <param name="StageHours">Hours the current stage takes in total, 0 while it stands.</param>
/// <param name="StageHoursLeft">Hours left in the current stage.</param>
/// <param name="HoursToTarget">Hours left until it reaches the target.</param>
public sealed record DivisionInfo(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeDefinition Type,
    CountryId Owner,
    ProvinceId Location,
    IReadOnlyList<ProvinceId> Path,
    int StageHours,
    int StageHoursLeft,
    int HoursToTarget);

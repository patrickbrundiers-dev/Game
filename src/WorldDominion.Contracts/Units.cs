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

    /// <summary>Warships. They live in sea zones instead of provinces.</summary>
    Ship,

    /// <summary>Warships that carry aircraft or drones.</summary>
    Carrier,

    /// <summary>Soldiers in trucks or armoured carriers.</summary>
    Motorized,

    /// <summary>Launchers for missiles.</summary>
    Missile,

    /// <summary>Unmanned aircraft and swarms.</summary>
    Drone,

    /// <summary>Beam weapons.</summary>
    Laser,

    /// <summary>Machines on legs.</summary>
    Walker,

    /// <summary>Aircraft that fight other aircraft.</summary>
    Fighter,

    /// <summary>Aircraft that attack troops and ships.</summary>
    AttackAircraft,

    /// <summary>Heavy aircraft that attack factories far away.</summary>
    Bomber,
}

/// <summary>Unit types that profit from the same technologies.</summary>
public enum UnitClass
{
    /// <summary>Soldiers, on foot or not.</summary>
    Infantry,

    /// <summary>Fighting vehicles.</summary>
    Armor,

    /// <summary>Missiles, drones and beam weapons.</summary>
    Artillery,

    /// <summary>Warships.</summary>
    Navy,

    /// <summary>Aircraft.</summary>
    Air,
}

/// <summary>What a wing of aircraft does on its own within its range.</summary>
public enum AirMission
{
    /// <summary>Nothing. It stays on the ground and burns no fuel.</summary>
    Rest,

    /// <summary>Protects the attacks of its side and fights those of the enemy.</summary>
    Superiority,

    /// <summary>Attacks enemy troops that take part in a battle.</summary>
    GroundSupport,

    /// <summary>Attacks factories of the enemy.</summary>
    Bombing,

    /// <summary>Attacks warships and transports of the enemy.</summary>
    NavalStrike,
}

/// <summary>Unchanging facts about a kind of division. A squadron of warships or a wing of aircraft counts as a division as well.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">Display name.</param>
/// <param name="Symbol">Symbol on the map.</param>
/// <param name="KilometresPerDay">Marching distance per day.</param>
/// <param name="Attack">Fighting power when attacking. For aircraft it is the power of their bombs.</param>
/// <param name="Defense">Fighting power when defending. For aircraft it is the power against other aircraft.</param>
/// <param name="Cost">Days of work for one factory to raise a division, without the work in its equipment.</param>
/// <param name="DivisionName">What a new division is called after its number, for example "Infanteriedivision".</param>
/// <param name="DivisionShortName">The same for the map, for example "Inf.Div.".</param>
/// <param name="Soldiers">Soldiers of a complete division.</param>
/// <param name="Equipment">Goods for a complete division.</param>
/// <param name="DailyNeeds">Goods that a division uses up every day.</param>
/// <param name="Protection">How well it withstands enemy power, in percent of a division of 1933.</param>
/// <param name="Requires">The technology that a country needs to raise it, or null if everyone can.</param>
/// <param name="Successor">The type that replaces it as soon as a country can raise that one.</param>
/// <param name="Range">How far aircraft can attack from their airfield, in kilometres. 0 for everything else.</param>
public sealed record UnitTypeDefinition(
    UnitTypeId Id,
    string Name,
    UnitSymbol Symbol,
    int KilometresPerDay,
    int Attack,
    int Defense,
    int Cost,
    string DivisionName,
    string DivisionShortName,
    int Soldiers,
    IReadOnlyList<GoodAmount> Equipment,
    IReadOnlyList<GoodAmount> DailyNeeds,
    int Protection = 100,
    TechnologyId? Requires = null,
    UnitTypeId? Successor = null,
    int Range = 0)
{
    /// <summary>Whether it is a squadron of warships.</summary>
    public bool IsNaval => Class == UnitClass.Navy;

    /// <summary>Whether it is a wing of aircraft.</summary>
    public bool IsAir => Class == UnitClass.Air;

    /// <summary>Whether it fights on land.</summary>
    public bool IsLand => !IsNaval && !IsAir;

    /// <summary>What a new wing does until it gets another order.</summary>
    public AirMission UsualMission => Symbol switch
    {
        UnitSymbol.Fighter => AirMission.Superiority,
        UnitSymbol.AttackAircraft => AirMission.GroundSupport,
        UnitSymbol.Bomber => AirMission.Bombing,
        _ => AirMission.Rest,
    };

    /// <summary>Which technologies improve it.</summary>
    public UnitClass Class => Symbol switch
    {
        UnitSymbol.Armor or UnitSymbol.Walker => UnitClass.Armor,
        UnitSymbol.Missile or UnitSymbol.Drone or UnitSymbol.Laser => UnitClass.Artillery,
        UnitSymbol.Ship or UnitSymbol.Carrier => UnitClass.Navy,
        UnitSymbol.Fighter or UnitSymbol.AttackAircraft or UnitSymbol.Bomber => UnitClass.Air,
        _ => UnitClass.Infantry,
    };
}

/// <summary>A division as the scenario places it.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">Where it stands. A province of the same country, or for warships a sea zone at its coast.</param>
public sealed record DivisionDefinition(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeId Type,
    CountryId Owner,
    PlaceId Location);

/// <summary>Current facts about a division, ready for display.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Name">Display name.</param>
/// <param name="ShortName">Name for the map.</param>
/// <param name="Type">Its unit type.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Location">The province or sea zone it is in. It changes when a stage of the march is complete.</param>
/// <param name="Path">The provinces and sea zones still to reach, the target last. Empty while it stands.</param>
/// <param name="StageHours">Hours the current stage takes in total, 0 while it stands.</param>
/// <param name="StageHoursLeft">Hours left in the current stage.</param>
/// <param name="HoursToTarget">Hours of marching left until it reaches the target. Fighting on the way takes longer.</param>
/// <param name="Strength">Soldiers and equipment. <see cref="DivisionCondition.Full"/> is complete, 0 is destroyed.</param>
/// <param name="Organisation">Readiness to fight. <see cref="DivisionCondition.Full"/> is fresh, at 0 it has to retreat.</param>
/// <param name="SupplyPercent">How well it is supplied, from 0 (cut off) to 100.</param>
/// <param name="IsFighting">Whether it attacks or defends right now.</param>
/// <param name="IsRetreating">Whether it is retreating. It takes no orders then.</param>
/// <param name="ArmyGroup">The army group that leads it, if any.</param>
/// <param name="Attack">Fighting power when attacking, with the technologies of its country.</param>
/// <param name="Defense">Fighting power when defending, with the technologies of its country.</param>
/// <param name="KilometresPerDay">Marching distance per day, with the technologies of its country.</param>
/// <param name="Mission">What it does if it is a wing of aircraft.</param>
/// <param name="Origin">The country that sent it if it consists of volunteers. They get no replacements.</param>
public sealed record DivisionInfo(
    DivisionId Id,
    string Name,
    string ShortName,
    UnitTypeDefinition Type,
    CountryId Owner,
    PlaceId Location,
    IReadOnlyList<PlaceId> Path,
    int StageHours,
    int StageHoursLeft,
    int HoursToTarget,
    int Strength,
    int Organisation,
    int SupplyPercent,
    bool IsFighting,
    bool IsRetreating,
    ArmyGroupId? ArmyGroup,
    int Attack,
    int Defense,
    int KilometresPerDay,
    AirMission Mission,
    CountryId? Origin = null);

/// <summary>Scale for strength and organisation. Whole numbers keep the simulation exact.</summary>
public static class DivisionCondition
{
    /// <summary>The value of a complete, fresh division.</summary>
    public const int Full = 10_000;
}

/// <summary>What an army group does on its own.</summary>
public enum ArmyGroupOrder
{
    /// <summary>Nothing. Its divisions wait for orders.</summary>
    None,

    /// <summary>Spreads its divisions along the border with a country.</summary>
    Hold,

    /// <summary>Does the same and attacks wherever it is stronger.</summary>
    Attack,
}

/// <summary>Current facts about an army group, ready for display.</summary>
/// <param name="Id">Its number.</param>
/// <param name="Owner">The country it belongs to.</param>
/// <param name="Number">Number within its country, for example 1 for the first army group.</param>
/// <param name="Order">What it does.</param>
/// <param name="Target">The country its order is directed against.</param>
/// <param name="DivisionCount">Number of divisions it leads.</param>
public sealed record ArmyGroupInfo(
    ArmyGroupId Id, CountryId Owner, int Number, ArmyGroupOrder Order, CountryId? Target, int DivisionCount);

/// <summary>A battle for a province or at sea.</summary>
/// <param name="Place">Where the defenders stand.</param>
/// <param name="Attacker">Country of the first attacker.</param>
/// <param name="Defender">Country of the first defender.</param>
/// <param name="AttackerCount">Number of attacking divisions.</param>
/// <param name="DefenderCount">Number of defending divisions.</param>
/// <param name="AttackerSharePercent">Share of the attackers in the fighting power still left, from 0 to 100.</param>
/// <param name="AttackerTactics">What tactics add to the power of the attackers, in percent.</param>
/// <param name="DefenderTactics">The same for the defenders.</param>
public sealed record BattleInfo(
    PlaceId Place,
    CountryId Attacker,
    CountryId Defender,
    int AttackerCount,
    int DefenderCount,
    int AttackerSharePercent,
    int AttackerTactics = 0,
    int DefenderTactics = 0);

/// <summary>An attack from the air on the last day, ready for display.</summary>
/// <param name="Owner">Who attacked.</param>
/// <param name="From">The airfield of the attackers.</param>
/// <param name="Target">What they attacked.</param>
/// <param name="Mission">What kind of attack it was.</param>
/// <param name="Wings">Number of attacking wings.</param>
/// <param name="SuccessPercent">How much of their power came through the enemy fighters.</param>
public sealed record AirRaidInfo(CountryId Owner, PlaceId From, PlaceId Target, AirMission Mission, int Wings, int SuccessPercent);

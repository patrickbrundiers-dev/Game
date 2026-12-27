namespace WorldDominion.Contracts;

/// <summary>
/// An order from a country. Players and the computer use the same commands,
/// and nothing else may change the world from outside.
/// </summary>
/// <param name="Issuer">The country that gives the order.</param>
public abstract record GameCommand(CountryId Issuer);

/// <summary>Sends a division to a province on the shortest way. If enemies stand there, it attacks. It leaves its army group.</summary>
public sealed record MoveDivision(CountryId Issuer, DivisionId Division, ProvinceId Target) : GameCommand(Issuer);

/// <summary>Stops a division in the province it is in.</summary>
public sealed record StopDivision(CountryId Issuer, DivisionId Division) : GameCommand(Issuer);

/// <summary>Begins a war at once.</summary>
public sealed record DeclareWar(CountryId Issuer, CountryId Target) : GameCommand(Issuer);

/// <summary>Adds a division to the end of the production queue.</summary>
public sealed record ProduceDivision(CountryId Issuer, UnitTypeId Type) : GameCommand(Issuer);

/// <summary>Removes an entry from the production queue. The work already done is lost.</summary>
/// <param name="Issuer">The country that gives the order.</param>
/// <param name="Index">Place in the queue, starting at 0.</param>
public sealed record CancelProduction(CountryId Issuer, int Index) : GameCommand(Issuer);

/// <summary>Forms a new army group without an order. The divisions leave their old ones.</summary>
public sealed record CreateArmyGroup(CountryId Issuer, IReadOnlyList<DivisionId> Divisions) : GameCommand(Issuer);

/// <summary>Moves divisions to an army group, or out of any with null.</summary>
public sealed record AssignToArmyGroup(CountryId Issuer, ArmyGroupId? Group, IReadOnlyList<DivisionId> Divisions)
    : GameCommand(Issuer);

/// <summary>Tells an army group what to do. Every order except <see cref="ArmyGroupOrder.None"/> needs a target.</summary>
public sealed record SetArmyGroupOrder(CountryId Issuer, ArmyGroupId Group, ArmyGroupOrder Order, CountryId? Target)
    : GameCommand(Issuer);

/// <summary>What became of a command.</summary>
public enum CommandResult
{
    /// <summary>The order is being carried out.</summary>
    Accepted,

    /// <summary>There is no such division, or it belongs to another country.</summary>
    NotYourDivision,

    /// <summary>There is no such province.</summary>
    UnknownProvince,

    /// <summary>The country's troops may not enter the target.</summary>
    NoAccess,

    /// <summary>No way over land leads to the target.</summary>
    NoPath,

    /// <summary>The division is retreating and takes no orders.</summary>
    Retreating,

    /// <summary>There is no such country, or it is the country itself, or it no longer exists.</summary>
    InvalidCountry,

    /// <summary>The two countries are at war already.</summary>
    AlreadyAtWar,

    /// <summary>There is no such unit type.</summary>
    UnknownUnitType,

    /// <summary>The production queue is full.</summary>
    QueueFull,

    /// <summary>The production queue has no such entry.</summary>
    NotInQueue,

    /// <summary>There is no such army group, or it belongs to another country.</summary>
    NotYourArmyGroup,
}

/// <summary>Something that happened in the simulation.</summary>
/// <param name="Time">When it happened.</param>
public abstract record GameEvent(GameTime Time);

/// <summary>A division reached the target of its march.</summary>
public sealed record DivisionArrived(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

/// <summary>A division had to end its march early because it may no longer enter the next province.</summary>
public sealed record DivisionHalted(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

/// <summary>A division could not go on attacking.</summary>
public sealed record AttackFailed(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

/// <summary>A division lost its battle and retreats.</summary>
public sealed record DivisionRetreated(GameTime Time, DivisionId Division, ProvinceId From) : GameEvent(Time);

/// <summary>A division no longer exists.</summary>
public sealed record DivisionDestroyed(GameTime Time, string Name, CountryId Owner, ProvinceId Province) : GameEvent(Time);

/// <summary>A new division is ready.</summary>
public sealed record DivisionFormed(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

/// <summary>Troops took a province.</summary>
public sealed record ProvinceCaptured(GameTime Time, ProvinceId Province, CountryId By, CountryId From) : GameEvent(Time);

/// <summary>A war began.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Attacker">Who declared it.</param>
/// <param name="Defender">Who was attacked.</param>
/// <param name="AttackerPower">Fighting power of the attacker's army.</param>
/// <param name="DefenderPower">Fighting power of the defender's army.</param>
public sealed record WarDeclared(
    GameTime Time, CountryId Attacker, CountryId Defender, long AttackerPower, long DefenderPower) : GameEvent(Time);

/// <summary>A country gave up. Its provinces went to those who occupied them, the rest to the victor.</summary>
public sealed record CountrySurrendered(GameTime Time, CountryId Country, CountryId Victor) : GameEvent(Time);

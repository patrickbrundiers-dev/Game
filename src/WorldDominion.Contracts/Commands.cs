namespace WorldDominion.Contracts;

/// <summary>
/// An order from a country. Players and the computer use the same commands,
/// and nothing else may change the world from outside.
/// </summary>
/// <param name="Issuer">The country that gives the order.</param>
public abstract record GameCommand(CountryId Issuer);

/// <summary>Sends a division to a province on the fastest way.</summary>
public sealed record MoveDivision(CountryId Issuer, DivisionId Division, ProvinceId Target) : GameCommand(Issuer);

/// <summary>Stops a division in the province it is in.</summary>
public sealed record StopDivision(CountryId Issuer, DivisionId Division) : GameCommand(Issuer);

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
}

/// <summary>Something that happened in the simulation.</summary>
/// <param name="Time">When it happened.</param>
public abstract record GameEvent(GameTime Time);

/// <summary>A division reached the target of its march.</summary>
public sealed record DivisionArrived(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

/// <summary>A division had to end its march early because it may no longer enter the next province.</summary>
public sealed record DivisionHalted(GameTime Time, DivisionId Division, ProvinceId Province) : GameEvent(Time);

namespace WorldDominion.Contracts;

/// <summary>What a country can ask an ally for.</summary>
public enum WishKind
{
    /// <summary>The ally makes arms for the country for a year.</summary>
    Arms,

    /// <summary>Both land in the same enemy province on the same day.</summary>
    Landing,

    /// <summary>The ally builds the next level of fortifications in one of its provinces.</summary>
    Fortification,

    /// <summary>The ally builds a factory in one of its provinces.</summary>
    Factory,

    /// <summary>The ally raises its strongest division for the fight on land next.</summary>
    Division,

    /// <summary>The ally builds its strongest squadron of warships next.</summary>
    Squadron,

    /// <summary>The ally builds its strongest wing of aircraft next.</summary>
    Wing,
}

/// <summary>What has become of a wish.</summary>
public enum WishState
{
    /// <summary>The ally has not answered yet.</summary>
    Pending,

    /// <summary>The ally has agreed.</summary>
    Granted,

    /// <summary>The ally has declined.</summary>
    Declined,
}

/// <summary>Why an ally declines.</summary>
public enum WishRefusal
{
    /// <summary>It does not think much of the country that asks.</summary>
    Distrust,

    /// <summary>It needs everything itself.</summary>
    OwnNeed,

    /// <summary>It has no troops or ships to spare that could get there.</summary>
    NoTroops,

    /// <summary>Even together both are too weak there.</summary>
    TooDangerous,

    /// <summary>It sees no use in it.</summary>
    NoUse,
}

/// <summary>How an agreement came to its end.</summary>
public enum WishEnd
{
    /// <summary>Everybody did what was agreed.</summary>
    Fulfilled,

    /// <summary>Nobody answered or came in time.</summary>
    Lapsed,

    /// <summary>One side did not keep its promise, and the other one does not forget it.</summary>
    Broken,

    /// <summary>One side called it off.</summary>
    CalledOff,

    /// <summary>An alliance or a war that it was about is over.</summary>
    Pointless,
}

/// <summary>
/// Something that a country has asked an ally for. It stays in the books after the answer until the agreement ends,
/// or until the country may ask for the same again.
/// </summary>
/// <param name="From">Who asks.</param>
/// <param name="To">The ally.</param>
/// <param name="Kind">What it is about.</param>
/// <param name="State">What has become of it.</param>
/// <param name="Until">When the time for an answer, the agreement or the waiting time ends.</param>
/// <param name="Province">Where to build or to land.</param>
/// <param name="Percent">Share of the ally's work for the state that goes into arms.</param>
/// <param name="Start">The day of the landing, as soon as it is agreed.</param>
/// <param name="HasFromCome">Whether troops of the country that asked have been on their way to the landing.</param>
/// <param name="HasToCome">The same for the ally.</param>
public readonly record struct AllyWish(
    CountryId From,
    CountryId To,
    WishKind Kind,
    WishState State,
    GameTime Until,
    ProvinceId? Province = null,
    int Percent = 0,
    GameTime? Start = null,
    bool HasFromCome = false,
    bool HasToCome = false)
{
    /// <summary>So many days pass between the consent and a common landing.</summary>
    public const int LandingDays = 30;

    /// <summary>So many days before a common landing both are reminded of it.</summary>
    public const int ReminderDays = 15;

    /// <summary>The share of arms that a country usually asks for.</summary>
    public const int UsualPercent = 10;

    /// <summary>Whether it is an agreement that binds both for some time.</summary>
    public bool IsBinding => State == WishState.Granted && Kind is WishKind.Arms or WishKind.Landing;
}

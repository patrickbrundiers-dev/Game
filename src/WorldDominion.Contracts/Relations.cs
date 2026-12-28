namespace WorldDominion.Contracts;

/// <summary>
/// How the computer's countries deal with each other once the plans of the scenario are used up. Without it they only follow
/// these plans, and conquered countries never return.
/// </summary>
/// <param name="From">Before this time nothing of it applies.</param>
/// <param name="GreatPowers">So many of the strongest countries count as great powers and choose a rival among each other.</param>
public sealed record WorldOrder(GameTime From, int GreatPowers);

/// <summary>What a country remembers about another one.</summary>
public enum MemoryKind
{
    /// <summary>The other one declared war on it.</summary>
    Attacked,

    /// <summary>The other one conquered it completely.</summary>
    Conquered,

    /// <summary>The other one entered a war to defend it.</summary>
    Helped,

    /// <summary>The other one gave notice of an alliance or a pact.</summary>
    BrokenTreaty,

    /// <summary>They fought a war that ended with a peace.</summary>
    Fought,

    /// <summary>The other one did it a favour in an event.</summary>
    Favoured,

    /// <summary>The other one offended it in an event.</summary>
    Offended,

    /// <summary>The other one supported its enemies or a movement against it. See <see cref="ForeignSupport"/>.</summary>
    Meddled,

    /// <summary>The other one struck it with nuclear weapons.</summary>
    Devastated,

    /// <summary>The other one was the first to strike somebody else with nuclear weapons.</summary>
    Appalled,
}

/// <summary>Something that a country remembers. It fades over the years.</summary>
/// <param name="Holder">Who remembers.</param>
/// <param name="About">Whom it is about.</param>
/// <param name="Kind">What happened.</param>
/// <param name="Since">When it happened last.</param>
public readonly record struct Memory(CountryId Holder, CountryId About, MemoryKind Kind, GameTime Since);

/// <summary>How far a conquered country is on its way back to independence.</summary>
/// <param name="Country">The country that no longer exists.</param>
/// <param name="Points">From 0 to <see cref="Full"/>.</param>
public readonly record struct Unrest(CountryId Country, int Points)
{
    /// <summary>With so many points the country becomes independent.</summary>
    public const int Full = 1000;
}

/// <summary>A conquered country or a colony and the country that holds its capital, ready for display.</summary>
/// <param name="Country">The country that does not exist.</param>
/// <param name="Occupier">Who holds its capital.</param>
/// <param name="Percent">How far it is on its way back to independence.</param>
/// <param name="Garrison">Divisions of the occupier in its provinces.</param>
/// <param name="NeededGarrison">With so many divisions there the unrest of a conquered country goes down and that of a colony grows only half as fast.</param>
/// <param name="IsColony">Whether the country has never existed before.</param>
public sealed record UnrestInfo(CountryId Country, CountryId Occupier, int Percent, int Garrison, int NeededGarrison, bool IsColony = false);

/// <summary>Why a country likes or dislikes another one.</summary>
public enum RelationReasonKind
{
    /// <summary>They are at war.</summary>
    War,

    /// <summary>The other one holds provinces that belonged to the country at the start.</summary>
    HoldsHomeland,

    /// <summary>Both are great powers, and the country sees its strongest opponent in the other one.</summary>
    Rival,

    /// <summary>The other one rules over the homelands of many others.</summary>
    Conqueror,

    /// <summary>See <see cref="MemoryKind.Attacked"/>.</summary>
    Attacked,

    /// <summary>See <see cref="MemoryKind.Conquered"/>.</summary>
    Conquered,

    /// <summary>See <see cref="MemoryKind.BrokenTreaty"/>.</summary>
    BrokenTreaty,

    /// <summary>See <see cref="MemoryKind.Fought"/>.</summary>
    Fought,

    /// <summary>They are allies.</summary>
    Alliance,

    /// <summary>One guarantees the other, or they have a pact of non-aggression.</summary>
    Treaty,

    /// <summary>Both are at war with the same country.</summary>
    CommonEnemy,

    /// <summary>Both have the same rival, or one is the rival of the other's rival.</summary>
    CommonRival,

    /// <summary>See <see cref="MemoryKind.Helped"/>.</summary>
    Helped,

    /// <summary>See <see cref="MemoryKind.Favoured"/>.</summary>
    Favoured,

    /// <summary>See <see cref="MemoryKind.Offended"/>.</summary>
    Offended,

    /// <summary>Their governments want the same, or the opposite.</summary>
    Ideology,

    /// <summary>See <see cref="MemoryKind.Meddled"/>.</summary>
    Meddled,

    /// <summary>See <see cref="MemoryKind.Devastated"/>.</summary>
    Devastated,

    /// <summary>See <see cref="MemoryKind.Appalled"/>.</summary>
    Appalled,
}

/// <summary>One reason and what it adds to the relation.</summary>
public readonly record struct RelationReason(RelationReasonKind Kind, int Points);

/// <summary>What a country thinks of another one, ready for display.</summary>
/// <param name="Country">Who thinks so.</param>
/// <param name="Other">Whom it is about.</param>
/// <param name="Points">From -100, hostile, to 100, friendly.</param>
/// <param name="Reasons">Why, the most important ones first.</param>
public sealed record RelationInfo(CountryId Country, CountryId Other, int Points, IReadOnlyList<RelationReason> Reasons);

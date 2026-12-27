namespace WorldDominion.Contracts;

/// <summary>What two countries have promised each other.</summary>
public enum TreatyKind
{
    /// <summary>Both defend each other, and their troops may enter each other's provinces.</summary>
    Alliance,

    /// <summary>The first country defends the second one, but not the other way round.</summary>
    Guarantee,

    /// <summary>Neither attacks the other.</summary>
    NonAggression,
}

/// <summary>A treaty in force. In mutual treaties <paramref name="First"/> is always the smaller ID.</summary>
/// <param name="Kind">What was promised.</param>
/// <param name="First">One side. For a guarantee, the country that gives it.</param>
/// <param name="Second">The other side.</param>
/// <param name="Until">When it ends, or null if it has no end.</param>
public readonly record struct Treaty(TreatyKind Kind, CountryId First, CountryId Second, GameTime? Until);

/// <summary>
/// A treaty of the scenario. If it does not exist at the start already, the computer offers it when its time has come.
/// </summary>
/// <param name="Kind">What is promised.</param>
/// <param name="First">One side. For a guarantee, the country that gives it.</param>
/// <param name="Second">The other side.</param>
/// <param name="From">When it begins.</param>
/// <param name="Until">When it ends, or null if it has no end.</param>
public sealed record TreatyDefinition(TreatyKind Kind, CountryId First, CountryId Second, GameTime From, GameTime? Until);

/// <summary>What one country can propose to another.</summary>
public enum OfferKind
{
    /// <summary>An alliance.</summary>
    Alliance,

    /// <summary>A pact of non-aggression.</summary>
    NonAggression,

    /// <summary>Peace in which both give back what they occupy.</summary>
    StatusQuoPeace,

    /// <summary>Peace in which both keep what they occupy, except for capitals.</summary>
    ConquestPeace,
}

/// <summary>A proposal without an answer yet.</summary>
/// <param name="Kind">What is proposed.</param>
/// <param name="From">Who proposes it.</param>
/// <param name="To">Who has to answer.</param>
/// <param name="Expires">When it lapses.</param>
/// <param name="Until">When the proposed treaty would end, or null if it would have no end.</param>
public readonly record struct DiplomaticOffer(OfferKind Kind, CountryId From, CountryId To, GameTime Expires, GameTime? Until);

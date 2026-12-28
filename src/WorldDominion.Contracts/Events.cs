namespace WorldDominion.Contracts;

/// <summary>What makes an event happen.</summary>
public enum EventTrigger
{
    /// <summary>The first day of its time at which all conditions are met. It happens only once in every country.</summary>
    Date,

    /// <summary>Chance. See <see cref="EventRules"/>.</summary>
    Chance,

    /// <summary>Only the decision about another event.</summary>
    Decision,
}

/// <summary>Which other country an event is about.</summary>
public enum EventPartner
{
    /// <summary>None.</summary>
    None,

    /// <summary>The one that the event names, or for the consequence of another event, the one that decided there.</summary>
    Named,

    /// <summary>A neighbour with whom the country is at peace.</summary>
    Neighbour,

    /// <summary>One of the great powers with whom the country is at peace.</summary>
    GreatPower,

    /// <summary>A country that likes it more than others and is at peace with it.</summary>
    Friend,

    /// <summary>The rival of a great power, or whoever likes the country least.</summary>
    Rival,
}

/// <summary>In which province an event happens.</summary>
public enum EventPlace
{
    /// <summary>Everywhere or nowhere in particular.</summary>
    None,

    /// <summary>A province of the country, the more likely the more people live there.</summary>
    Province,

    /// <summary>The same, but only at the coast.</summary>
    Coast,

    /// <summary>The province of the capital.</summary>
    Capital,
}

/// <summary>What has to be true for a country, so that an event can happen there.</summary>
public enum EventConditionKind
{
    /// <summary>It is not at war.</summary>
    Peace,

    /// <summary>It is at war.</summary>
    War,

    /// <summary>It has at least this many factories.</summary>
    Factories,

    /// <summary>It has at most this many factories.</summary>
    FewFactories,

    /// <summary>It is one of the great powers, which means the countries with the strongest industry.</summary>
    GreatPower,

    /// <summary>It knows a technology.</summary>
    Knows,

    /// <summary>It rules over provinces that belonged to others at the start.</summary>
    Occupier,

    /// <summary>The other country is not at war.</summary>
    PartnerPeace,

    /// <summary>The other country is at war.</summary>
    PartnerWar,

    /// <summary>The two countries are not allied.</summary>
    NotAllied,

    /// <summary>The two countries are allied.</summary>
    Allied,

    /// <summary>The treasury holds the income of at least this many days.</summary>
    Money,

    /// <summary>The treasury holds the income of at most this many days.</summary>
    LittleMoney,

    /// <summary>The satisfaction of its people is at most this. It is always true without domestic politics.</summary>
    Dissatisfied,

    /// <summary>It is a democracy. It is always true without domestic politics.</summary>
    Democracy,
}

/// <summary>A condition of an event.</summary>
/// <param name="Kind">What has to be true.</param>
/// <param name="Value">A number, if the kind needs one.</param>
/// <param name="Technology">A technology, if the kind needs one.</param>
public sealed record EventCondition(EventConditionKind Kind, int Value = 0, TechnologyId? Technology = null);

/// <summary>What a decision brings about.</summary>
public enum EventEffectKind
{
    /// <summary>The treasury gains or loses the income of this many days.</summary>
    Money,

    /// <summary>The other country gets the income of this many days of the country, which pays for it.</summary>
    Gift,

    /// <summary>The province gains or loses this many thousandths of its inhabitants.</summary>
    Population,

    /// <summary>The province gets this many factories, as far as it has room, or loses them.</summary>
    Factories,

    /// <summary>This many thousandths of the factories in the province stand still until they are repaired.</summary>
    Damage,

    /// <summary>For some days, something improves by this many percent, or gets worse.</summary>
    Improvement,

    /// <summary>The other country likes the country more, or less if the amount is negative.</summary>
    Relation,

    /// <summary>All countries under the rule of the country become this many points more restive, or calmer.</summary>
    Unrest,

    /// <summary>The country promises to defend the other one.</summary>
    Guarantee,

    /// <summary>The country declares war on the other one.</summary>
    War,

    /// <summary>The people become this many points more satisfied, or less. See <see cref="Politics"/>.</summary>
    Satisfaction,

    /// <summary>Another movement rules from now on, maybe in another form.</summary>
    Government,

    /// <summary>After some days, another event happens in the other country. There, this country is the other one.</summary>
    Event,
}

/// <summary>One consequence of a decision.</summary>
/// <param name="Kind">What changes.</param>
/// <param name="Amount">By how much. See <see cref="EventEffectKind"/>.</param>
/// <param name="Days">How long it lasts, or how long it takes until the next event.</param>
/// <param name="Improves">What improves, for <see cref="EventEffectKind.Improvement"/>.</param>
/// <param name="Next">The next event, for <see cref="EventEffectKind.Event"/>.</param>
/// <param name="Country">Whom it concerns instead of the other country of the event.</param>
/// <param name="Party">Who rules, for <see cref="EventEffectKind.Government"/>.</param>
/// <param name="Form">How it rules, or null if that does not change.</param>
public sealed record EventEffect(
    EventEffectKind Kind, int Amount = 0, int Days = 0, ResearchEffectKind? Improves = null, WorldEventId? Next = null, CountryId? Country = null,
    PartyId? Party = null, GovernmentForm? Form = null);

/// <summary>One of the possible decisions about an event.</summary>
/// <param name="Label">What stands on the button.</param>
/// <param name="News">What the newspaper writes about the decision.</param>
/// <param name="Weight">How likely the computer decides like this, compared with the other choices. Zero means never.</param>
/// <param name="Effects">What it brings about.</param>
public sealed record EventChoice(string Label, string News, int Weight, IReadOnlyList<EventEffect> Effects);

/// <summary>
/// Something that can happen in a country. Texts may contain <c>{country}</c>, <c>{partner}</c> and <c>{province}</c>.
/// </summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Title">Headline.</param>
/// <param name="Text">What has happened.</param>
/// <param name="Trigger">What makes it happen.</param>
/// <param name="Country">The only country where it can happen, or null for all of them.</param>
/// <param name="Partner">Which other country it is about. Without one, it does not happen.</param>
/// <param name="PartnerCountry">The other country, if the event names it.</param>
/// <param name="Place">In which province it happens.</param>
/// <param name="From">Not before this time.</param>
/// <param name="Until">Not from this time on.</param>
/// <param name="Weight">How likely chance picks it, compared with others.</param>
/// <param name="PauseYears">How long it does not happen again in the same country. Zero means never again.</param>
/// <param name="Importance">How important it is for the newspaper, from 0 to 100.</param>
/// <param name="Conditions">All of them have to be met.</param>
/// <param name="Choices">The possible decisions. Without any, the event is only news.</param>
public sealed record WorldEventDefinition(
    WorldEventId Id,
    string Title,
    string Text,
    EventTrigger Trigger,
    CountryId? Country,
    EventPartner Partner,
    CountryId? PartnerCountry,
    EventPlace Place,
    GameTime? From,
    GameTime? Until,
    int Weight,
    int PauseYears,
    int Importance,
    IReadOnlyList<EventCondition> Conditions,
    IReadOnlyList<EventChoice> Choices);

/// <summary>All events of a scenario and how often they happen.</summary>
/// <param name="DailyChance">How likely chance picks an event for a country on a day, in ten thousandths.</param>
/// <param name="DecisionDays">After this time, the most likely decision is taken if there was none.</param>
/// <param name="All">The events, sorted by ID.</param>
public sealed record EventRules(int DailyChance, int DecisionDays, IReadOnlyList<WorldEventDefinition> All);

/// <summary>An event about which a country has to decide.</summary>
/// <param name="Event">Which one.</param>
/// <param name="Country">Who decides.</param>
/// <param name="Partner">The other country, if there is one.</param>
/// <param name="Province">Where it happened, if it was in one province.</param>
/// <param name="Ends">When the most likely decision is taken.</param>
public sealed record OpenEvent(WorldEventId Event, CountryId Country, CountryId? Partner, ProvinceId? Province, GameTime Ends);

/// <summary>An event that will happen as the consequence of a decision.</summary>
/// <param name="Event">Which one.</param>
/// <param name="Country">Where.</param>
/// <param name="Partner">Who caused it.</param>
/// <param name="Due">When.</param>
public readonly record struct PlannedEvent(WorldEventId Event, CountryId Country, CountryId Partner, GameTime Due);

/// <summary>When an event happened last in a country.</summary>
public readonly record struct PastEvent(WorldEventId Event, CountryId Country, GameTime Time);

/// <summary>An improvement that ends some day. It can make things worse as well.</summary>
/// <param name="Country">Whose it is.</param>
/// <param name="Kind">What improves.</param>
/// <param name="Percent">By how much, compared with the value without any technology.</param>
/// <param name="Until">When it ends.</param>
/// <param name="Source">The event that caused it.</param>
public readonly record struct TemporaryImprovement(CountryId Country, ResearchEffectKind Kind, int Percent, GameTime Until, WorldEventId Source);

/// <summary>An event with everything that a player needs for a decision.</summary>
/// <param name="Open">The event as it happened.</param>
/// <param name="Definition">Its texts and choices.</param>
/// <param name="Choices">Whether each choice is possible now.</param>
/// <param name="Default">Number of the choice that is taken without a decision.</param>
/// <param name="DailyIncome">What the treasury gets on a usual day, in thousandths. Effects on money are counted in it.</param>
public sealed record EventInfo(
    OpenEvent Open, WorldEventDefinition Definition, IReadOnlyList<CommandResult> Choices, int Default, long DailyIncome);

/// <summary>What a piece of news is about.</summary>
public enum NewsKind
{
    /// <summary>An event. The subject is its ID and the number is that of the decision, or -1 without one.</summary>
    Event,

    /// <summary>The first country attacked the second one.</summary>
    War,

    /// <summary>The first country entered the war against the second one. The subject is the country that it supports.</summary>
    WarJoined,

    /// <summary>The first country took provinces from the second one. The number says how many in this month.</summary>
    Conquest,

    /// <summary>The first country gave up. The second one is the victor.</summary>
    Surrender,

    /// <summary>The first country lives on after a peace with the second one, which conquered it.</summary>
    PeaceDictated,

    /// <summary>The two countries made peace.</summary>
    Peace,

    /// <summary>The two countries are allies now.</summary>
    Alliance,

    /// <summary>The first country promises to defend the second one.</summary>
    Guarantee,

    /// <summary>The two countries have a pact of non-aggression.</summary>
    Pact,

    /// <summary>The first country gave notice of a treaty with the second one.</summary>
    TreatyCancelled,

    /// <summary>The first country is independent again. The second one liberated it.</summary>
    Liberation,

    /// <summary>The first country has freed itself from the second one.</summary>
    Independence,

    /// <summary>The first country came into being. It was a colony of the second one, which let it go.</summary>
    Decolonisation,

    /// <summary>The first country depends on the second one from now on.</summary>
    Dependence,

    /// <summary>The first country does not depend on the second one any more. The number is the <see cref="DependencyEnd"/>.</summary>
    Release,

    /// <summary>The people of the first country demand independence from the second one.</summary>
    Demand,

    /// <summary>A province went from the second country to the first one in peace. The subject is the province.</summary>
    Transfer,

    /// <summary>The first country is the first one in the world that knows a technology. The subject is the technology.</summary>
    Technology,

    /// <summary>An economic crisis began in the first country. It came from the second one, if there is one.</summary>
    Crisis,

    /// <summary>The first country has overcome its economic crisis.</summary>
    Recovery,

    /// <summary>The first country does not pay its debts any more.</summary>
    Bankruptcy,

    /// <summary>The first country has voted, and its government stays. The subject is the movement, the number its share in percent.</summary>
    Election,

    /// <summary>The first country has elected a new government. The subject is the movement, the number its share in percent.</summary>
    NewGovernment,

    /// <summary>The government of the first country was overthrown. The subject is the new movement, the number the <see cref="GovernmentForm"/>.</summary>
    Coup,

    /// <summary>The first country gets free elections.</summary>
    Freedom,

    /// <summary>The government of the first country has abolished elections. The subject is the ruling movement.</summary>
    ElectionsAbolished,

    /// <summary>The first country secretly helps the enemies of the second one. The subject is the country that it helps.</summary>
    Support,

    /// <summary>The second country threatens the first one because of that. The subject is the country that gets the help.</summary>
    SupportThreat,

    /// <summary>The first country has nuclear weapons for the first time. The number is 1 if nobody had any before.</summary>
    NuclearPower,

    /// <summary>The first country has struck the second one with nuclear weapons. The number counts thousands of dead, and the subject is the province, or null if several were struck.</summary>
    NuclearStrike,

    /// <summary>Soot has darkened the sky after nuclear strikes. The first country made the last one.</summary>
    NuclearWinter,
}

/// <summary>A piece of news for the world's newspaper.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Kind">What it is about.</param>
/// <param name="Importance">From 0 to 100.</param>
/// <param name="First">The country it is about.</param>
/// <param name="Second">Another country, if there is one.</param>
/// <param name="Subject">The ID of something else that it is about. See <see cref="NewsKind"/>.</param>
/// <param name="Number">A number. See <see cref="NewsKind"/>.</param>
/// <param name="Province">Where an event happened, if it was in one province.</param>
public sealed record NewsItem(
    GameTime Time, NewsKind Kind, int Importance, CountryId First, CountryId? Second = null, string? Subject = null, int Number = 0, ProvinceId? Province = null);

/// <summary>Everything about events in the middle of a game.</summary>
/// <param name="Random">State of the generator that chooses events and the computer's decisions.</param>
/// <param name="Open">Events that wait for a decision, sorted by country and event.</param>
/// <param name="Planned">Events that will happen, in the order in which they were planned.</param>
/// <param name="Past">When events happened last, sorted by event and country.</param>
/// <param name="Improvements">Improvements that end some day, in the order in which they began.</param>
/// <param name="News">The news, oldest first.</param>
public sealed record EventSnapshot(
    long Random,
    IReadOnlyList<OpenEvent> Open,
    IReadOnlyList<PlannedEvent> Planned,
    IReadOnlyList<PastEvent> Past,
    IReadOnlyList<TemporaryImprovement> Improvements,
    IReadOnlyList<NewsItem> News);

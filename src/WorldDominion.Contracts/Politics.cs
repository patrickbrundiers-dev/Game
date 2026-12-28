namespace WorldDominion.Contracts;

/// <summary>Who decides in a country.</summary>
public enum GovernmentForm
{
    /// <summary>The people elect their government every few years.</summary>
    Democracy,

    /// <summary>A few people rule. Other movements exist, but there are no free elections.</summary>
    Authoritarian,

    /// <summary>One movement rules and forbids all others.</summary>
    Dictatorship,

    /// <summary>A monarch rules without a parliament that could stop them.</summary>
    Monarchy,
}

/// <summary>What a government does to keep its people behind it.</summary>
public enum DomesticPolicy
{
    /// <summary>Nothing in particular.</summary>
    None,

    /// <summary>It spends money on better living conditions. The people become more satisfied.</summary>
    Reforms,

    /// <summary>It spends money on newspapers and radio, so that the ruling movement gains support.</summary>
    Propaganda,

    /// <summary>It lets the police act against its opponents. A coup becomes less likely, but satisfaction falls. Democracies do not do that.</summary>
    Repression,
}

/// <summary>Rules of a scenario for domestic politics. Without them, nothing of the kind exists.</summary>
/// <param name="ElectionMonths">Months between two elections where nothing else is known.</param>
/// <param name="MostLoss">What the output loses when nobody is satisfied any more, in percent.</param>
/// <param name="UnrestLimit">Below this satisfaction a government without elections can be overthrown.</param>
/// <param name="DemocracyLimit">The same for a democracy.</param>
/// <param name="Parties">All political movements, sorted by ID. At least one of them is not radical.</param>
/// <param name="Starts">How the countries stand at the start, sorted by ID. Every country has one.</param>
public sealed record PoliticsRules(
    int ElectionMonths, int MostLoss, int UnrestLimit, int DemocracyLimit, IReadOnlyList<PartyDefinition> Parties, IReadOnlyList<PoliticsStart> Starts);

/// <summary>A political movement that exists in many countries.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">What it is called where it has no name of its own.</param>
/// <param name="ColorRgb">Its colour as 0xRRGGBB.</param>
/// <param name="Form">How it rules when it took power by force.</param>
/// <param name="IsRadical">Whether it wants to abolish elections. It gains support when people are dissatisfied.</param>
/// <param name="Aggression">What it adds to the aggression of the computer's countries. See <see cref="AiProfile"/>.</param>
/// <param name="UsualSupport">Its support in thousandths where a country does not say otherwise.</param>
/// <param name="Effects">What it changes while it rules.</param>
/// <param name="Trend">How popular it is in the world over the years, sorted by year.</param>
public sealed record PartyDefinition(
    PartyId Id,
    string Name,
    int ColorRgb,
    GovernmentForm Form,
    bool IsRadical,
    int Aggression,
    int UsualSupport,
    IReadOnlyList<PartyEffect> Effects,
    IReadOnlyList<PartyTrend> Trend);

/// <summary>Something that a ruling movement improves, or makes worse.</summary>
/// <param name="Kind">What it changes.</param>
/// <param name="Percent">By how much, compared with the value without any technology.</param>
public readonly record struct PartyEffect(ResearchEffectKind Kind, int Percent);

/// <summary>How popular a movement is in the world in a year. Between two years it changes evenly.</summary>
/// <param name="Year">The year.</param>
/// <param name="Percent">Compared with the start of the scenario.</param>
public readonly record struct PartyTrend(int Year, int Percent);

/// <summary>Domestic politics of a country at the start.</summary>
/// <param name="Country">The country.</param>
/// <param name="Form">Who decides.</param>
/// <param name="Ruling">The movement that rules.</param>
/// <param name="Satisfaction">How satisfied its people are, up to <see cref="Politics.Full"/>.</param>
/// <param name="ElectionMonths">Months between two elections, or 0 if it is as usual.</param>
/// <param name="NextElection">When the next election is, if it is known.</param>
/// <param name="Support">Support of the movements in thousandths, sorted by ID. Those left out have what is usual.</param>
/// <param name="Names">What movements are called in this country, sorted by ID.</param>
public sealed record PoliticsStart(
    CountryId Country,
    GovernmentForm Form,
    PartyId Ruling,
    int Satisfaction,
    int ElectionMonths,
    GameTime? NextElection,
    IReadOnlyList<PartySupport> Support,
    IReadOnlyList<PartyName> Names);

/// <summary>How many people stand behind a movement, in thousandths.</summary>
public readonly record struct PartySupport(PartyId Party, int Permille);

/// <summary>What a movement is called in a country.</summary>
public readonly record struct PartyName(PartyId Party, string Name);

/// <summary>Domestic politics of a country in the middle of a game.</summary>
/// <param name="Country">The country.</param>
/// <param name="Form">Who decides.</param>
/// <param name="Ruling">The movement that rules.</param>
/// <param name="RulingSince">Since when it rules, or null if since the start.</param>
/// <param name="Satisfaction">How satisfied its people are, from 0 to <see cref="Full"/>.</param>
/// <param name="Weariness">How tired they are of the fallen, up to <see cref="MostWeariness"/>.</param>
/// <param name="NewFallen">Soldiers who have fallen since the satisfaction was last counted.</param>
/// <param name="Policy">What the government does to stay in power.</param>
/// <param name="NextElection">When the next election is, in a democracy.</param>
/// <param name="FormSince">When the form of government changed last, or null if it is that of the start.</param>
/// <param name="Support">Support of every movement, sorted by ID. Together it is <see cref="Full"/>.</param>
public sealed record Politics(
    CountryId Country,
    GovernmentForm Form,
    PartyId Ruling,
    GameTime? RulingSince,
    int Satisfaction,
    int Weariness,
    long NewFallen,
    DomesticPolicy Policy,
    GameTime? NextElection,
    GameTime? FormSince,
    IReadOnlyList<PartySupport> Support)
{
    /// <summary>Everybody is satisfied, or stands behind one movement.</summary>
    public const int Full = 1000;

    /// <summary>People do not get more tired of a war than this.</summary>
    public const int MostWeariness = 350;
}

/// <summary>Why people are satisfied or not.</summary>
public enum SatisfactionReasonKind
{
    /// <summary>What every government can count on.</summary>
    Usual,

    /// <summary>The form of government.</summary>
    Form,

    /// <summary>How many stand behind the ruling movement.</summary>
    Support,

    /// <summary>Nobody has been able to vote for many years.</summary>
    LongRule,

    /// <summary>What the state spends on its people.</summary>
    Social,

    /// <summary>An economic crisis.</summary>
    Crisis,

    /// <summary>Factories work for the army and not for the people.</summary>
    Armament,

    /// <summary>The country is at war.</summary>
    War,

    /// <summary>Soldiers have fallen.</summary>
    Fallen,

    /// <summary>Enemies stand in the country.</summary>
    Occupied,

    /// <summary>What the government does to stay in power.</summary>
    Policy,
}

/// <summary>One reason and what it adds to the satisfaction.</summary>
public readonly record struct SatisfactionReason(SatisfactionReasonKind Kind, int Points);

/// <summary>A movement in a country, ready for display.</summary>
/// <param name="Definition">The movement.</param>
/// <param name="Name">What it is called there.</param>
/// <param name="Permille">Its support in thousandths.</param>
/// <param name="IsRuling">Whether it rules.</param>
public sealed record PartyInfo(PartyDefinition Definition, string Name, int Permille, bool IsRuling);

/// <summary>Domestic politics of a country, ready for display. Money is counted in thousandths.</summary>
/// <param name="State">What is saved about them.</param>
/// <param name="Parties">All movements, the strongest first.</param>
/// <param name="Goal">Where the satisfaction is going to if nothing changes.</param>
/// <param name="Reasons">Why, the most important ones first.</param>
/// <param name="OutputPercent">What satisfaction adds to the output, or takes from it if it is negative.</param>
/// <param name="CoupChance">Chance in percent that the government is overthrown within a year if nothing changes.</param>
/// <param name="CoupBelow">Below this satisfaction it can be overthrown.</param>
/// <param name="PolicyCosts">What every policy costs per day, by the number of the <see cref="DomesticPolicy"/>.</param>
/// <param name="CanCallElection">Whether the government can bring the next election forward now.</param>
/// <param name="CanFree">Whether the government can allow free elections now.</param>
/// <param name="CanAbolish">Whether the ruling movement can abolish elections now.</param>
public sealed record PoliticsInfo(
    Politics State,
    IReadOnlyList<PartyInfo> Parties,
    int Goal,
    IReadOnlyList<SatisfactionReason> Reasons,
    int OutputPercent,
    int CoupChance,
    int CoupBelow,
    IReadOnlyList<long> PolicyCosts,
    CommandResult CanCallElection,
    CommandResult CanFree,
    CommandResult CanAbolish)
{
    /// <summary>The movement that rules.</summary>
    public PartyInfo Ruling => Parties.Single(party => party.IsRuling);
}

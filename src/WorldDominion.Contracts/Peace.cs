namespace WorldDominion.Contracts;

/// <summary>A conquered country about whose provinces their conqueror still has to decide. Until then the conqueror keeps them.</summary>
/// <param name="Loser">The country that gave up.</param>
/// <param name="Victor">Who holds these provinces and decides about them.</param>
/// <param name="Ends">When the conqueror simply keeps everything, if nothing was decided.</param>
/// <param name="Partners">Who fought against the loser as well, sorted.</param>
/// <param name="Provinces">What the conqueror took from the loser, sorted.</param>
public sealed record PeaceConference(
    CountryId Loser, CountryId Victor, GameTime Ends, IReadOnlyList<CountryId> Partners, IReadOnlyList<ProvinceId> Provinces);

/// <summary>A conquered province that its conqueror gives away.</summary>
/// <param name="Province">The province.</param>
/// <param name="Country">Who gets it.</param>
public readonly record struct ProvinceAward(ProvinceId Province, CountryId Country);

/// <summary>What a defeated country owes the victor. It ends early if the two fight again.</summary>
/// <param name="Country">Who lost.</param>
/// <param name="To">Who won.</param>
/// <param name="Percent">Share of the taxes that it pays to the victor.</param>
/// <param name="IsDisarmed">Whether it may have only a small army, without anything that needs fuel, sails or flies, and may not begin a war.</param>
/// <param name="Until">When it ends.</param>
public readonly record struct PeaceDuty(CountryId Country, CountryId To, int Percent, bool IsDisarmed, GameTime Until);

/// <summary>Limits of a peace.</summary>
public static class PeaceTerms
{
    /// <summary>The highest share of its taxes that a country can be made to pay.</summary>
    public const int MostPercent = 50;
}

/// <summary>A country next to others in a table.</summary>
/// <param name="Country">The country.</param>
/// <param name="Provinces">Its provinces.</param>
/// <param name="Population">Thousands of inhabitants.</param>
/// <param name="Industry">Factories.</param>
/// <param name="Divisions">Divisions on land.</param>
/// <param name="Squadrons">Warships.</param>
/// <param name="Wings">Wings of aircraft.</param>
/// <param name="Power">Fighting power of its divisions on land.</param>
/// <param name="Technologies">Technologies that it knows.</param>
/// <param name="Enemies">With how many countries it is at war.</param>
/// <param name="DebtPercent">Its debts in percent of the output of a year.</param>
/// <param name="CrisisLoss">What an economic crisis takes from its output, in percent.</param>
/// <param name="Satisfaction">How satisfied its people are in percent, or null without domestic politics.</param>
public sealed record CountryComparison(
    CountryId Country, int Provinces, long Population, int Industry, int Divisions, int Squadrons, int Wings, long Power, int Technologies, int Enemies,
    int DebtPercent, int CrisisLoss, int? Satisfaction = null);

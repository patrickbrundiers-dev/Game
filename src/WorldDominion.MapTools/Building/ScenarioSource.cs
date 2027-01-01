using System.Text.Json;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.MapTools.Building;

/// <summary>
/// Hand-written description of a scenario: which modern administrative areas belonged to which country.
/// See docs/map-data.md for the meaning of each part.
/// </summary>
internal sealed record ScenarioSource(
    int FormatVersion,
    string Id,
    string Name,
    string StartDate,
    SourceDataset Source,
    SourceDataset Lakes,
    IReadOnlyList<SourceCountry> Countries,
    SourceFactory Factory,
    IReadOnlyList<SourceGood> Goods,
    IReadOnlyList<SourceSea> Seas,
    IReadOnlyList<SourceStrait> Straits,
    IReadOnlyList<SourceUnitType> UnitTypes,
    IReadOnlyList<SourceTechnology> Technologies,
    IReadOnlyList<SourceDivision> Divisions,
    IReadOnlyList<SourceTreaty> Treaties,
    IReadOnlyList<SourceGoal> Goals,
    SourceOrder? Order,
    IReadOnlyList<SourceRule> Rules,
    IReadOnlyList<SourceOverride> Overrides,
    IReadOnlyList<SourceCut> Cuts,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyList<SourceTransfer> Transfers,
    IReadOnlyDictionary<string, int> Industry,
    IReadOnlyDictionary<string, int> Populations,
    IReadOnlyList<SourcePopulationRegion> PopulationRegions,
    SourceLand? Land,
    EventRulesModel? Events,
    FinanceRulesModel? Finance,
    PoliticsRulesModel? Politics,
    IReadOnlyList<ColonyModel>? Colonies,
    IReadOnlyList<DependencyModel>? Dependencies,
    IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Deposits,
    IReadOnlyList<string> Exclude)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.CamelCase, false) },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private const int SupportedFormat = 17;

    public static ScenarioSource Read(Stream stream)
    {
        var source = JsonSerializer.Deserialize<ScenarioSource>(stream, Options)
            ?? throw new MapBuildException("The scenario source is empty.");
        return source.FormatVersion == SupportedFormat
            ? source
            : throw new MapBuildException($"The scenario source has format {source.FormatVersion}, expected {SupportedFormat}.");
    }
}

internal sealed record SourceDataset(string Name, string Url, string Sha256, string License);

/// <summary>A country. The population in thousands covers only provinces that are not listed in populations.</summary>
internal sealed record SourceCountry(
    string Id,
    string Name,
    string OfficialName,
    string Government,
    CapitalDefinition Capital,
    string Color,
    bool Playable,
    int Population,
    EconomyMode Economy = EconomyMode.Peace,
    int Aggression = 0,
    string? ExpansionFrom = null,
    int KnownUntil = SourceCountry.UsualKnowledge,
    IReadOnlyList<ResearchBranch>? Strengths = null,
    NameForm Form = NameForm.Plain)
{
    /// <summary>What a country without much industry knows at the start.</summary>
    public const int UsualKnowledge = 1920;
}

/// <summary>A raw material without inputs, or something made of goods that come before it in the list.</summary>
internal sealed record SourceGood(string Id, string Name, int Price, int Work, IReadOnlyDictionary<string, int> Inputs);

/// <summary>A sea zone. Coasts belong to the first zone in the list that contains them, so rings may overlap and reach over land.</summary>
internal sealed record SourceSea(
    string Id, string Name, double[] Centre, IReadOnlyList<string> Links, IReadOnlyList<IReadOnlyList<double[]>> Rings);

/// <summary>A link between two sea zones that these provinces control.</summary>
internal sealed record SourceStrait(string First, string Second, IReadOnlyList<string> Guards);

/// <summary>What the land does to troops, and what it is like in every province. Without it all land is open.</summary>
/// <param name="Provinces">For every province its terrain and its climate from January to December: D for dry, M for mud, S for snow.</param>
/// <param name="Fortifications">The levels at the start of the provinces that have fortifications.</param>
internal sealed record SourceLand(
    IReadOnlyList<SourceTerrain> Terrains,
    IReadOnlyList<WeatherDefinition> Weathers,
    int RiverPenalty,
    SourceFortification Fortification,
    IReadOnlyDictionary<string, int> Fortifications,
    IReadOnlyList<string[]> Rivers,
    IReadOnlyDictionary<string, string[]> Provinces);

internal sealed record SourceTerrain(string Id, string Name, int AttackPenalty, int VehiclePenalty, int MarchPercent);

internal sealed record SourceFortification(int MostLevels, int PenaltyPerLevel, int Cost, IReadOnlyDictionary<string, int> Materials);

/// <summary>How the population grows in the given areas of the map data. Growth is a list of years, each with its rate for 100,000 people.</summary>
internal sealed record SourcePopulationRegion(string Id, string Name, IReadOnlyList<string> Areas, IReadOnlyList<int[]> Growth);

/// <summary>What a new factory costs.</summary>
internal sealed record SourceFactory(int Cost, IReadOnlyDictionary<string, int> Materials);

/// <summary>A kind of division.</summary>
internal sealed record SourceUnitType(
    string Id,
    string Name,
    UnitSymbol Symbol,
    int KilometresPerDay,
    int Attack,
    int Defense,
    int Cost,
    string DivisionName,
    string DivisionShortName,
    int Soldiers,
    IReadOnlyDictionary<string, int> Equipment,
    IReadOnlyDictionary<string, int> DailyNeeds,
    int Protection = 100,
    string? Requires = null,
    string? Successor = null,
    int Range = 0);

/// <summary>A technology. The order in the file does not matter.</summary>
internal sealed record SourceTechnology(
    string Id,
    string Name,
    string Text,
    ResearchBranch Branch,
    int Year,
    int Cost,
    IReadOnlyList<string> Requires,
    IReadOnlyList<SourceEffect> Effects,
    IReadOnlyDictionary<string, int>? Origins = null,
    bool National = false);

/// <summary>What a technology improves, for one class of units or for all.</summary>
internal sealed record SourceEffect(ResearchEffectKind Kind, int Percent, UnitClass? Units = null);

/// <summary>A division at the start. The province of warships is a sea zone. The number follows from its place in the list, so new ones are added at the end.</summary>
internal sealed record SourceDivision(string Name, string ShortName, string Type, string Country, string Province);

/// <summary>A treaty of the time. Without a beginning it exists at the start.</summary>
internal sealed record SourceTreaty(TreatyKind Kind, string First, string Second, string? From = null, string? Until = null);

/// <summary>A country that the computer wants to conquer from a certain day on.</summary>
internal sealed record SourceOrder(string From, int GreatPowers);

internal sealed record SourceGoal(string Country, string Target, string From);

/// <summary>A province that gets another owner on a certain day, if its owner still holds it in peace.</summary>
internal sealed record SourceTransfer(string Province, string Country, string From);

/// <summary>Default for all areas of one modern country. Split is "unit", "region" or "none".
/// If it was one province in earlier versions of the scenario, saved games still know that one.</summary>
internal sealed record SourceRule(string Country, string Source, string Split, string? Name = null, bool WasOneProvince = false);

/// <summary>Joins areas, given by ISO 3166-2 code or as "COUNTRY/Region", into one province. Beats the rules.</summary>
internal sealed record SourceOverride(
    string Country,
    string Id,
    string Name,
    IReadOnlyList<string> Units,
    IReadOnlyList<string>? Regions = null);

/// <summary>Moves the part of the areas that lies inside the ring into a province of its own.</summary>
internal sealed record SourceCut(
    string Country,
    string Id,
    string Name,
    IReadOnlyList<string> Units,
    IReadOnlyList<double[]> Ring);

/// <summary>The map cannot be built from the given input.</summary>
public sealed class MapBuildException(string message) : Exception(message);

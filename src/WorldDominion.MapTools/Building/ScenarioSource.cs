using System.Text.Json;
using WorldDominion.Contracts;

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
    IReadOnlyList<SourceRule> Rules,
    IReadOnlyList<SourceOverride> Overrides,
    IReadOnlyList<SourceCut> Cuts,
    IReadOnlyDictionary<string, string> Names,
    IReadOnlyList<string> Exclude)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static ScenarioSource Read(Stream stream) =>
        JsonSerializer.Deserialize<ScenarioSource>(stream, Options)
        ?? throw new MapBuildException("The scenario source is empty.");
}

internal sealed record SourceDataset(string Name, string Url, string Sha256, string License);

internal sealed record SourceCountry(
    string Id,
    string Name,
    string OfficialName,
    string Government,
    CapitalDefinition Capital,
    string Color,
    bool Playable);

/// <summary>Default for all areas of one modern country. Split is "unit", "region" or "none".</summary>
internal sealed record SourceRule(string Country, string Source, string Split, string? Name = null);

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

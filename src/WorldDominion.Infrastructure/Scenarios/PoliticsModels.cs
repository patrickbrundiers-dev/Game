using System.Globalization;
using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>Rules for domestic politics as they stand in a file. The hand-written source of a scenario uses the same form.</summary>
/// <param name="ElectionMonths">See <see cref="PoliticsRules"/>.</param>
/// <param name="MostLoss">See <see cref="PoliticsRules"/>.</param>
/// <param name="UnrestLimit">See <see cref="PoliticsRules"/>.</param>
/// <param name="DemocracyLimit">See <see cref="PoliticsRules"/>.</param>
/// <param name="Parties">All political movements.</param>
/// <param name="Starts">How the countries stand at the start.</param>
public sealed record PoliticsRulesModel(
    int ElectionMonths, int MostLoss, int UnrestLimit, int DemocracyLimit, IReadOnlyList<PartyModel> Parties, IReadOnlyList<PoliticsStartModel> Starts)
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>The rules that the file describes.</summary>
    /// <exception cref="FormatException">A colour or a date is not written as it should be.</exception>
    public PoliticsRules ToRules() => new(
        ElectionMonths,
        MostLoss,
        UnrestLimit,
        DemocracyLimit,
        [.. Parties.Select(party => new PartyDefinition(
                new(party.Id),
                party.Name,
                party.Color is ['#', _, _, _, _, _, _]
                    ? int.Parse(party.Color.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)
                    : throw new FormatException($"'{party.Color}' is not a colour of the form #rrggbb."),
                party.Form,
                party.Radical,
                party.Aggression,
                party.UsualSupport,
                [.. (party.Effects ?? []).Select(effect => new PartyEffect(effect.Kind, effect.Percent))],
                [.. (party.Trend ?? []).Select(trend => trend is [var year, var percent]
                    ? new PartyTrend(year, percent)
                    : throw new FormatException($"The trend of {party.Id} is not a list of years and percentages."))]))
            .OrderBy(party => party.Id)],
        [.. Starts.Select(start => new PoliticsStart(
                new(start.Country),
                start.Form,
                new(start.Ruling),
                start.Satisfaction,
                start.ElectionMonths,
                start.NextElection is null
                    ? null
                    : GameTime.FromDateTime(DateTime.ParseExact(start.NextElection, DateFormat, CultureInfo.InvariantCulture)),
                [.. (start.Support ?? new Dictionary<string, int>()).Select(entry => new PartySupport(new(entry.Key), entry.Value)).OrderBy(entry => entry.Party)],
                [.. (start.Names ?? new Dictionary<string, string>()).Select(entry => new PartyName(new(entry.Key), entry.Value)).OrderBy(entry => entry.Party)]))
            .OrderBy(start => start.Country)]);

    /// <summary>The form for the file.</summary>
    public static PoliticsRulesModel From(PoliticsRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new(
            rules.ElectionMonths,
            rules.MostLoss,
            rules.UnrestLimit,
            rules.DemocracyLimit,
            [.. rules.Parties.Select(party => new PartyModel(
                party.Id.Value,
                party.Name,
                $"#{party.ColorRgb:x6}",
                party.Form,
                party.IsRadical,
                party.Aggression,
                party.UsualSupport,
                [.. party.Effects.Select(effect => new PartyEffectModel(effect.Kind, effect.Percent))],
                [.. party.Trend.Select(trend => new[] { trend.Year, trend.Percent })]))],
            [.. rules.Starts.Select(start => new PoliticsStartModel(
                start.Country.Value,
                start.Form,
                start.Ruling.Value,
                start.Satisfaction,
                start.ElectionMonths,
                start.NextElection?.ToDateTime().ToString(DateFormat, CultureInfo.InvariantCulture),
                start.Support.ToDictionary(entry => entry.Party.Value, entry => entry.Permille),
                start.Names.ToDictionary(entry => entry.Party.Value, entry => entry.Name)))]);
    }
}

/// <summary>A political movement in a file. See <see cref="PartyDefinition"/>.</summary>
/// <param name="Id">Stable ID.</param>
/// <param name="Name">What it is called where it has no name of its own.</param>
/// <param name="Color">Its colour as #rrggbb.</param>
/// <param name="Form">How it rules when it took power by force.</param>
/// <param name="Radical">Whether it wants to abolish elections.</param>
/// <param name="Aggression">What it adds to the aggression of the computer's countries.</param>
/// <param name="UsualSupport">Its usual support in thousandths.</param>
/// <param name="Effects">What it changes while it rules.</param>
/// <param name="Trend">Pairs of a year and its popularity in the world in percent.</param>
public sealed record PartyModel(
    string Id,
    string Name,
    string Color,
    GovernmentForm Form = GovernmentForm.Democracy,
    bool Radical = false,
    int Aggression = 0,
    int UsualSupport = 0,
    IReadOnlyList<PartyEffectModel>? Effects = null,
    IReadOnlyList<int[]>? Trend = null);

/// <summary>See <see cref="PartyEffect"/>.</summary>
/// <param name="Kind">What it changes.</param>
/// <param name="Percent">By how much.</param>
public sealed record PartyEffectModel(ResearchEffectKind Kind, int Percent);

/// <summary>Domestic politics of a country at the start, in a file. See <see cref="PoliticsStart"/>.</summary>
/// <param name="Country">ID of the country.</param>
/// <param name="Form">Who decides.</param>
/// <param name="Ruling">ID of the movement that rules.</param>
/// <param name="Satisfaction">How satisfied its people are.</param>
/// <param name="ElectionMonths">Months between two elections, or 0 if it is as usual.</param>
/// <param name="NextElection">Date of the next election, if it is known.</param>
/// <param name="Support">Support in thousandths by the ID of the movement.</param>
/// <param name="Names">What movements are called there, by their ID.</param>
public sealed record PoliticsStartModel(
    string Country,
    GovernmentForm Form,
    string Ruling,
    int Satisfaction,
    int ElectionMonths = 0,
    string? NextElection = null,
    IReadOnlyDictionary<string, int>? Support = null,
    IReadOnlyDictionary<string, string>? Names = null);

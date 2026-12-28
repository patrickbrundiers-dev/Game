using System.Globalization;
using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>Events as they stand in a file. The hand-written source of a scenario uses the same form, so whatever is usual can be left out.</summary>
/// <param name="DailyChance">See <see cref="EventRules"/>.</param>
/// <param name="DecisionDays">See <see cref="EventRules"/>.</param>
/// <param name="All">The events in any order.</param>
public sealed record EventRulesModel(int DailyChance, int DecisionDays, IReadOnlyList<EventModel> All)
{
    /// <summary>Turns the model into rules.</summary>
    /// <exception cref="ArgumentException">An ID is not valid.</exception>
    /// <exception cref="FormatException">A date is not valid.</exception>
    public EventRules ToRules() => new(DailyChance, DecisionDays, [.. All.Select(entry => entry.ToDefinition()).OrderBy(entry => entry.Id)]);

    /// <summary>Turns rules into a model.</summary>
    public static EventRulesModel From(EventRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new(rules.DailyChance, rules.DecisionDays, [.. rules.All.OrderBy(entry => entry.Id).Select(EventModel.FromDefinition)]);
    }
}

/// <summary>See <see cref="WorldEventDefinition"/>. Dates have the form <c>yyyy-MM-dd</c>.</summary>
#pragma warning disable CS1573 // The names are those of the definition.
public sealed record EventModel(
    string Id,
    string Title,
    string Text,
    EventTrigger Trigger,
    string? Country = null,
    EventPartner Partner = EventPartner.None,
    string? PartnerCountry = null,
    EventPlace Place = EventPlace.None,
    string? From = null,
    string? Until = null,
    int Weight = 0,
    int PauseYears = 0,
    int Importance = 50,
    IReadOnlyList<EventConditionModel>? Conditions = null,
    IReadOnlyList<EventChoiceModel>? Choices = null)
#pragma warning restore CS1573
{
    private const string DateFormat = "yyyy-MM-dd";

    internal WorldEventDefinition ToDefinition() => new(
        new(Id),
        Title,
        Text,
        Trigger,
        Country is null ? null : new CountryId(Country),
        Partner,
        PartnerCountry is null ? null : new CountryId(PartnerCountry),
        Place,
        ParseDate(From),
        ParseDate(Until),
        Weight,
        PauseYears,
        Importance,
        [.. (Conditions ?? []).Select(condition => new EventCondition(
            condition.Kind, condition.Value, condition.Technology is null ? null : new TechnologyId(condition.Technology)))],
        [.. (Choices ?? []).Select(choice => new EventChoice(
            choice.Label,
            choice.News,
            choice.Weight,
            [.. (choice.Effects ?? []).Select(effect => new EventEffect(
                effect.Kind,
                effect.Amount,
                effect.Days,
                effect.Improves,
                effect.Next is null ? null : new WorldEventId(effect.Next),
                effect.Country is null ? null : new CountryId(effect.Country),
                effect.Party is null ? null : new PartyId(effect.Party),
                effect.Form))]))]);

    internal static EventModel FromDefinition(WorldEventDefinition entry) => new(
        entry.Id.Value,
        entry.Title,
        entry.Text,
        entry.Trigger,
        entry.Country?.Value,
        entry.Partner,
        entry.PartnerCountry?.Value,
        entry.Place,
        FormatDate(entry.From),
        FormatDate(entry.Until),
        entry.Weight,
        entry.PauseYears,
        entry.Importance,
        [.. entry.Conditions.Select(condition => new EventConditionModel(condition.Kind, condition.Value, condition.Technology?.Value))],
        [.. entry.Choices.Select(choice => new EventChoiceModel(
            choice.Label,
            choice.News,
            choice.Weight,
            [.. choice.Effects.Select(effect => new EventEffectModel(
                effect.Kind, effect.Amount, effect.Days, effect.Improves, effect.Next?.Value, effect.Country?.Value, effect.Party?.Value, effect.Form))]))]);

    private static GameTime? ParseDate(string? text) => text is null
        ? null
        : GameTime.FromDateTime(DateTime.ParseExact(text, DateFormat, CultureInfo.InvariantCulture));

    private static string? FormatDate(GameTime? time) => time?.ToDateTime().ToString(DateFormat, CultureInfo.InvariantCulture);
}

/// <summary>See <see cref="EventCondition"/>.</summary>
/// <param name="Kind">What has to be true.</param>
/// <param name="Value">A number, if the kind needs one.</param>
/// <param name="Technology">ID of a technology, if the kind needs one.</param>
public sealed record EventConditionModel(EventConditionKind Kind, int Value = 0, string? Technology = null);

/// <summary>See <see cref="EventChoice"/>.</summary>
/// <param name="Label">What stands on the button.</param>
/// <param name="News">What the newspaper writes.</param>
/// <param name="Weight">How likely the computer decides like this.</param>
/// <param name="Effects">What it brings about, if anything.</param>
public sealed record EventChoiceModel(string Label, string News, int Weight, IReadOnlyList<EventEffectModel>? Effects = null);

/// <summary>See <see cref="EventEffect"/>.</summary>
/// <param name="Kind">What changes.</param>
/// <param name="Amount">By how much.</param>
/// <param name="Days">How long.</param>
/// <param name="Improves">What improves.</param>
/// <param name="Next">ID of the next event.</param>
/// <param name="Country">ID of the country that it concerns instead of the other one.</param>
/// <param name="Party">ID of the movement that rules from now on.</param>
/// <param name="Form">How it rules.</param>
public sealed record EventEffectModel(
    EventEffectKind Kind, int Amount = 0, int Days = 0, ResearchEffectKind? Improves = null, string? Next = null, string? Country = null,
    string? Party = null, GovernmentForm? Form = null);

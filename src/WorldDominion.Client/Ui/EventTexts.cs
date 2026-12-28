using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Says in words what a decision about an event brings about.</summary>
internal static class EventTexts
{
    /// <summary>One consequence, and whether it is good for the country. Null means that it depends.</summary>
    public static (string Text, bool? IsGood) Describe(GameSession session, EventInfo info, EventEffect effect)
    {
        var partner = (effect.Country ?? info.Open.Partner) is { } id ? session.GetCountry(id).Definition : null;
        var province = info.Open.Province is { } place ? session.GetProvince(place).Definition.Name : string.Empty;
        return effect.Kind switch
        {
            EventEffectKind.Money => ($"Kasse {Signed(effect.Amount * info.DailyIncome)}", effect.Amount > 0),
            EventEffectKind.Gift => ($"Kasse {Signed(-effect.Amount * info.DailyIncome)}, das Geld bekommt {Phrases.Nominative(partner!)}", false),
            EventEffectKind.Population => ($"Einwohner in {province} {effect.Amount / 10.0:+0.0;−0.0} %".Replace('.', ','), effect.Amount > 0),
            EventEffectKind.Factories => ($"Fabriken in {province} {effect.Amount:+0;−0}", effect.Amount > 0),
            EventEffectKind.Damage => ($"{effect.Amount / 10} % der Fabriken in {province} stehen erst einmal still", false),
            EventEffectKind.Improvement => ($"{Improvement(effect.Improves!.Value)} {effect.Amount:+0;−0} % für {Duration(effect.Days)}", effect.Amount > 0),
            EventEffectKind.Relation => effect.Amount > 0
                ? ($"Besseres Verhältnis zu {Phrases.Dative(partner!)}", true)
                : ($"Schlechteres Verhältnis zu {Phrases.Dative(partner!)}", false),
            EventEffectKind.Unrest => effect.Amount > 0 ? ("Mehr Unruhe in eroberten Ländern", false) : ("Weniger Unruhe in eroberten Ländern", true),
            EventEffectKind.Guarantee => ($"Du garantierst die Unabhängigkeit von {Phrases.Dative(partner!)}", null),
            EventEffectKind.Satisfaction => ($"Zufriedenheit {Texts.Points(effect.Amount)}", effect.Amount > 0),
            EventEffectKind.Government => ($"An der Macht: {Party(session, info, effect)}", null),
            EventEffectKind.War => ($"Krieg gegen {Phrases.Accusative(partner!)}", false),
            _ => ($"{Capitalised(Phrases.Nominative(partner!))} {(partner!.Form == NameForm.Plural ? "werden" : "wird")} darauf antworten", null),
        };
    }

    private static string Party(GameSession session, EventInfo info, EventEffect effect)
    {
        var name = session.GetCountry(info.Open.Country).Politics?.Parties.FirstOrDefault(party => party.Definition.Id == effect.Party)?.Name;
        return effect.Form is { } form ? $"{name}, {Texts.Form(form)}" : name ?? string.Empty;
    }

    /// <summary>What an event improves for some time.</summary>
    public static string Improvement(ResearchEffectKind kind) => kind switch
    {
        ResearchEffectKind.Attack => "Angriff",
        ResearchEffectKind.Defense => "Verteidigung",
        ResearchEffectKind.Speed => "Tempo der Truppen",
        ResearchEffectKind.Industry => "Leistung der Fabriken",
        ResearchEffectKind.Extraction => "Förderung von Rohstoffen",
        ResearchEffectKind.Construction => "Bautempo",
        _ => "Forschung",
    };

    private static string Duration(int days) => days < 60 ? $"{days} Tage" : $"{(days + 15) / 30} Monate";

    private static string Signed(long thousandths) => $"{(thousandths > 0 ? "+" : "−")}{Texts.Thousandths(Math.Abs(thousandths))}";

    private static string Capitalised(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}

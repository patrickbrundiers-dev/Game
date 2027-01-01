using WorldDominion.Application;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Ui;

/// <summary>Writes the headlines and texts of the newspaper.</summary>
internal static class NewsTexts
{
    /// <summary>Headline and text of a piece of news.</summary>
    public static (string Headline, string Text) Write(GameSession session, NewsItem item)
    {
        var first = session.GetCountry(item.First).Definition;
        var second = item.Second is { } id ? session.GetCountry(id).Definition : null;
        var (nominative, dative) = (Phrases.Nominative(first), second is null ? string.Empty : Phrases.Dative(second));
        var isPlural = first.Form == NameForm.Plural;
        string Verb(string singular, string plural) => isPlural ? plural : singular;
        var (headline, text) = item.Kind switch
        {
            NewsKind.Event => WriteEvent(session, item, first, second),
            NewsKind.War => (
                $"{nominative} {Verb("greift", "greifen")} {Phrases.Accusative(second!)} an",
                $"Am {Day(item)} hat {(isPlural ? "die Regierung" : nominative)} {dative} den Krieg erklärt. An der Grenze wird geschossen."),
            NewsKind.WarJoined => (
                $"{nominative} {Verb("tritt", "treten")} in den Krieg ein",
                $"{nominative} {Verb("steht", "stehen")} jetzt an der Seite von {Phrases.Dative(session.GetCountry(new CountryId(item.Subject!)).Definition)} "
                    + $"und {Verb("kämpft", "kämpfen")} gegen {Phrases.Accusative(second!)}."),
            NewsKind.Conquest => (
                item.Number == 1 ? $"{nominative} {Verb("erobert", "erobern")} eine Provinz" : $"{nominative} {Verb("rückt", "rücken")} vor",
                $"Truppen aus {Phrases.Dative(first)} haben in diesem Monat {(item.Number == 1 ? "eine Provinz" : $"{item.Number} Provinzen")} von {dative} eingenommen."),
            NewsKind.Surrender => (
                $"{nominative} {Verb("gibt", "geben")} auf",
                $"Am {Day(item)} hat {(isPlural ? "die Regierung" : nominative)} vor {dative} kapituliert. Die Waffen schweigen."),
            NewsKind.PeaceDictated => (
                $"{nominative} {Verb("besteht", "bestehen")} weiter",
                $"Der Sieger hat entschieden: Nach dem Frieden mit {dative} {Verb("bleibt", "bleiben")} {nominative} ein eigener Staat."),
            NewsKind.Peace => ($"Frieden zwischen {Phrases.Dative(first)} und {dative}", $"Seit dem {Day(item)} schweigen die Waffen. Beide Seiten haben einen Vertrag unterschrieben."),
            NewsKind.Alliance => ($"{nominative} und {Phrases.Nominative(second!)} sind Verbündete", "Beide versprechen, einander im Krieg beizustehen."),
            NewsKind.Guarantee => ($"{nominative} {Verb("schützt", "schützen")} {Phrases.Accusative(second!)}", $"Wer {Phrases.Accusative(second!)} angreift, bekommt es auch mit {Phrases.Dative(first)} zu tun."),
            NewsKind.Pact => ($"Pakt zwischen {Phrases.Dative(first)} und {dative}", "Beide versprechen, einander nicht anzugreifen."),
            NewsKind.TreatyCancelled => ($"{nominative} {Verb("kündigt", "kündigen")} einen Vertrag", $"Betroffen ist ein Abkommen mit {dative}."),
            NewsKind.Liberation => ($"{nominative} {Verb("ist", "sind")} wieder frei", $"Die Besatzung ist vorbei. Den Weg dafür hat der Sieg von {dative} frei gemacht."),
            NewsKind.Independence => ($"{nominative} {Verb("ist", "sind")} unabhängig", $"Nach Jahren der Unruhe endet die Herrschaft von {dative}. In den Straßen wird gefeiert."),
            NewsKind.Decolonisation => (
                $"{nominative} {Verb("wird", "werden")} unabhängig",
                DescribeFreedom(first, dative)),
            NewsKind.Dependence => (
                $"{nominative} {Verb("wird", "werden")} abhängig von {dative}",
                $"Eine eigene Regierung gibt es weiter. Über Krieg, Frieden und einen Teil der Steuern bestimmt aber {Phrases.Nominative(second!)}."),
            NewsKind.Release => (
                $"{nominative} {Verb("entscheidet", "entscheiden")} wieder selbst",
                (DependencyEnd)item.Number switch
                {
                    DependencyEnd.Released => $"Die Regierung von {Phrases.Dative(second!)} verzichtet auf alle Vorrechte im Land.",
                    DependencyEnd.Broken => $"Die Regierung sagt sich gegen den Willen von {dative} los. Der Streit ist damit nicht vorbei.",
                    _ => $"Schritt für Schritt ist das Land selbstständig geworden. Die Vorrechte von {dative} enden heute.",
                }),
            NewsKind.Demand => (
                $"Rufe nach Unabhängigkeit {In(first)}",
                $"Auf den Plätzen fordern Tausende einen eigenen Staat. Noch {(second!.Form == NameForm.Plural ? "bestimmen" : "bestimmt")} {Phrases.Nominative(second)} über das Land."),
            NewsKind.Support => (
                $"{nominative} {Verb("mischt", "mischen")} sich ein",
                $"Geld, Waffen oder Freiwillige gehen heimlich {To(session, item)}. {Capitalise(Phrases.Nominative(second!))} {(second!.Form == NameForm.Plural ? "protestieren" : "protestiert")}."),
            NewsKind.SupportThreat => (
                $"{Phrases.Nominative(second!)} {(second!.Form == NameForm.Plural ? "drohen" : "droht")} {Phrases.Dative(first)}",
                $"Zu lange ging Hilfe {To(session, item)}. Alle Zusagen, einander nicht anzugreifen, gelten nicht mehr."),
            NewsKind.NuclearPower => (
                $"{nominative} {Verb("hat", "haben")} die Atombombe",
                item.Number == 1
                    ? "Eine einzige Bombe zerstört eine ganze Stadt. Nach diesem Versuch ist kein Krieg mehr wie zuvor."
                    : "Messgeräte in aller Welt haben den Versuch bemerkt. Jetzt muss jeder Gegner mit einem Gegenschlag rechnen."),
            NewsKind.NuclearStrike => (
                $"Atomschlag gegen {Phrases.Accusative(second!)}",
                $"{(item.Subject is { } place ? session.GetProvince(new ProvinceId(place)).Definition.Name : "Mehrere Orte zugleich")}: Rund {Texts.People(item.Number * 1000L)} Menschen sind tot, noch mehr verletzt und verstrahlt. "
                    + $"Den Befehl gab die Regierung von {Phrases.Dative(first)}."),
            NewsKind.NuclearWinter => (
                "Der Himmel wird dunkel",
                "Der Ruß brennender Städte nimmt den Feldern in aller Welt die Sonne. Die Ernten fallen aus, auch in Ländern, die niemanden angegriffen haben."),
            NewsKind.Transfer => (
                $"{session.GetProvince(new ProvinceId(item.Subject!)).Definition.Name}: Die Fahne wechselt",
                $"Die Provinz gehört jetzt zu {Phrases.Dative(first)}. Bisher gehörte sie zu {dative}."),
            NewsKind.Crisis => (
                $"Wirtschaftskrise {In(first)}",
                second is null
                    ? "Banken schließen, Fabriken entlassen ihre Arbeiter. Niemand weiß, wie lange das dauert."
                    : $"Die Krise greift über den Handel mit {dative} auf {Phrases.Accusative(first)} über. Fabriken entlassen ihre Arbeiter."),
            NewsKind.Recovery => ($"{nominative} {Verb("überwindet", "überwinden")} die Krise", "Die Fabriken haben wieder Aufträge, und die Schlangen vor den Arbeitsämtern sind verschwunden."),
            NewsKind.Bankruptcy => (
                $"{nominative} {Verb("ist", "sind")} pleite",
                $"Die Regierung zahlt ihre Schulden nicht mehr. Wer dem Land Geld geliehen hat, geht leer aus, und so bald leiht ihm niemand wieder etwas."),
            NewsKind.Election => (
                $"Wahl {In(first)}: Regierung bestätigt",
                $"Stärkste Kraft bleibt „{Party(session, item)}“ mit {item.Number} % der Stimmen. Die Regierung macht weiter."),
            NewsKind.NewGovernment => (
                $"Machtwechsel {In(first)}",
                $"Die Wahl gewinnt „{Party(session, item)}“ mit {item.Number} % der Stimmen. Die alte Regierung räumt ihre Büros."),
            NewsKind.Coup => (
                $"Umsturz {In(first)}",
                $"Die Regierung ist gestürzt. An der Macht ist jetzt „{Party(session, item)}“. {(GovernmentForm)item.Number switch
                {
                    GovernmentForm.Democracy => "Bald soll frei gewählt werden.",
                    GovernmentForm.Dictatorship => "Alle anderen Parteien werden verboten.",
                    _ => "Wahlen soll es vorerst nicht geben.",
                }}"),
            NewsKind.Freedom => ($"Freie Wahlen {In(first)}", "Die Regierung gibt nach. Zum ersten Mal seit langer Zeit dürfen die Menschen selbst entscheiden, wer sie regiert."),
            NewsKind.ElectionsAbolished => (
                $"Keine Wahlen mehr {In(first)}",
                $"„{Party(session, item)}“ regiert von nun an ohne Parlament. Gegner der Regierung fürchten um ihre Freiheit."),
            _ => WriteTechnology(session, item, first),
        };
        return (Capitalise(headline), Capitalise(text));
    }

    /// <summary>Title and text of an event, with all names in their place.</summary>
    public static (string Title, string Text) Describe(GameSession session, OpenEvent open, WorldEventDefinition definition) =>
        (Fill(session, definition.Title, open.Country, open.Partner, open.Province), Fill(session, definition.Text, open.Country, open.Partner, open.Province));

    /// <summary>
    /// How a colony becomes free. Many of them can do so in the same month, so there is more than one text. A country keeps its own
    /// whenever the page is opened.
    /// </summary>
    private static string DescribeFreedom(CountryDefinition country, string ruler) => (country.Name.Length % 3) switch
    {
        0 => $"Um Mitternacht {(country.Form == NameForm.Plural ? "wurden" : "wurde")} {Phrases.Nominative(country)} ein eigener Staat. Bis dahin gehörte das Land zu {ruler}. Der Abschied verläuft ohne Krieg.",
        1 => $"In {country.Capital.Name} weht eine neue Fahne. Die Herrschaft von {ruler} ist vorbei, die ersten eigenen Minister legen den Eid ab.",
        _ => $"Das Land gehört nicht mehr zu {ruler}. In {country.Capital.Name} feiern die Menschen bis in den Morgen.",
    };

    private static (string Headline, string Text) WriteEvent(GameSession session, NewsItem item, CountryDefinition first, CountryDefinition? second)
    {
        var definition = session.Events.First(entry => entry.Id.Value == item.Subject);
        var province = item.Province is { } id ? session.GetProvince(id).Definition.Name : null;
        var text = Phrases.Fill(definition.Text, first, second, province);
        if (item.Number < 0 || item.Number >= definition.Choices.Count)
        {
            return (Phrases.Fill(definition.Title, first, second, province), text);
        }

        // The first sentence about the decision is the headline, the rest comes before the story.
        var news = Phrases.Fill(definition.Choices[item.Number].News, first, second, province);
        var end = news.IndexOf(". ", StringComparison.Ordinal);
        return end < 0 ? (news.TrimEnd('.'), text) : (news[..end], $"{news[(end + 2)..]} {text}");
    }

    private static (string Headline, string Text) WriteTechnology(GameSession session, NewsItem item, CountryDefinition first)
    {
        var technology = session.Technologies.First(entry => entry.Id.Value == item.Subject);
        return ($"Neu aus {Phrases.Dative(first)}: {technology.Name}", $"{technology.Text} Noch beherrscht das kein anderes Land.");
    }

    private static string Fill(GameSession session, string text, CountryId country, CountryId? partner, ProvinceId? province) => Phrases.Fill(
        text,
        session.GetCountry(country).Definition,
        partner is { } other ? session.GetCountry(other).Definition : null,
        province is { } id ? session.GetProvince(id).Definition.Name : null);

    private static string Party(GameSession session, NewsItem item) =>
        session.GetCountry(item.First).Politics?.Parties.FirstOrDefault(party => party.Definition.Id.Value == item.Subject)?.Name ?? string.Empty;

    private static string Day(NewsItem item)
    {
        var date = item.Time.ToDateTime();
        return $"{date.Day}. {Texts.Months[date.Month - 1]}";
    }

    /// <summary>To whom the help goes that a piece of news is about.</summary>
    private static string To(GameSession session, NewsItem item) => $"an {Phrases.Accusative(session.GetCountry(new CountryId(item.Subject!)).Definition)}";

    /// <summary>"in Deutschland", "im Irak", "in der Schweiz".</summary>
    private static string In(CountryDefinition country) =>
        Phrases.Dative(country) is var name && name.StartsWith("dem ", StringComparison.Ordinal) ? $"im {name[4..]}" : $"in {name}";

    private static string Capitalise(string text) => char.ToUpper(text[0], Texts.Numbers) + text[1..];
}

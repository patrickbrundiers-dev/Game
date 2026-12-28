using System.Text;
using System.Text.RegularExpressions;
using WorldDominion.Contracts;

namespace WorldDominion.Application;

/// <summary>
/// Puts the names of countries into German sentences. Some of them have an article and some are plural, which changes the verb as well.
/// </summary>
public static partial class Phrases
{
    /// <summary>The name as a subject, for example "die Schweiz".</summary>
    public static string Nominative(CountryDefinition country)
    {
        ArgumentNullException.ThrowIfNull(country);
        return country.Form switch
        {
            NameForm.Masculine => $"der {country.Name}",
            NameForm.Feminine => $"die {country.Name}",
            NameForm.Neuter => $"das {country.Name}",
            NameForm.Plural => $"die {Weaken(country.Name)}",
            _ => country.Name,
        };
    }

    /// <summary>The name after words like "von", for example "der Schweiz".</summary>
    public static string Dative(CountryDefinition country)
    {
        ArgumentNullException.ThrowIfNull(country);
        return country.Form switch
        {
            NameForm.Masculine or NameForm.Neuter => $"dem {country.Name}",
            NameForm.Feminine => $"der {Weaken(country.Name)}",
            NameForm.Plural => $"den {Weaken(country.Name)}",
            _ => country.Name,
        };
    }

    /// <summary>The name as an object, for example "den Irak".</summary>
    public static string Accusative(CountryDefinition country)
    {
        ArgumentNullException.ThrowIfNull(country);
        return country.Form == NameForm.Masculine ? $"den {country.Name}" : Nominative(country);
    }

    /// <summary>
    /// Fills the placeholders of an event. <c>{country}</c> and <c>{partner}</c> are subjects. With <c>:dat</c> or <c>:acc</c> they get
    /// another case, and <c>:to</c> gives a direction. <c>{hilft|helfen}</c> is a verb of the country and <c>{hilft|helfen:partner}</c>
    /// one of the other country.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="country">The country where it happens.</param>
    /// <param name="partner">The other country, if there is one.</param>
    /// <param name="province">Name of the province, if there is one.</param>
    public static string Fill(string text, CountryDefinition country, CountryDefinition? partner = null, string? province = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(country);
        var (result, position) = (new StringBuilder(), 0);
        foreach (Match match in Placeholder().Matches(text))
        {
            result.Append(text, position, match.Index - position);
            position = match.Index + match.Length;
            var (word, form) = (match.Groups["word"].Value, match.Groups["form"].Value);
            if (word == "province")
            {
                result.Append(province);
            }
            else if (word.Contains('|', StringComparison.Ordinal))
            {
                var subject = form == "partner" ? partner ?? country : country;
                result.Append(word.Split('|')[subject.Form == NameForm.Plural ? 1 : 0]);
            }
            else
            {
                AppendName(result, word == "partner" ? partner ?? country : country, form);
            }
        }

        return result.Append(text, position, text.Length - position).ToString();
    }

    private static void AppendName(StringBuilder result, CountryDefinition country, string form)
    {
        var name = form switch
        {
            "dat" => Dative(country),
            "acc" => Accusative(country),
            "to" => country.Form == NameForm.Plain ? $"nach {country.Name}" : $"in {Accusative(country)}",
            _ => Nominative(country),
        };

        // "in dem Irak" is one word shorter in German.
        foreach (var (before, article, together) in new[]
        {
            ("in ", "dem ", "im "), ("In ", "dem ", "Im "), ("von ", "dem ", "vom "), ("Von ", "dem ", "Vom "),
            ("bei ", "dem ", "beim "), ("zu ", "dem ", "zum "), ("zu ", "der ", "zur "),
        })
        {
            if (name.StartsWith(article, StringComparison.Ordinal) && result.ToString().EndsWith($" {before}", StringComparison.Ordinal)
                || (name.StartsWith(article, StringComparison.Ordinal) && result.ToString() == before))
            {
                result.Length -= before.Length;
                result.Append(together);
                name = name[article.Length..];
                break;
            }
        }

        var beginsSentence = result.Length == 0 || (result.Length > 1 && result[^1] == ' ' && result[^2] is '.' or '?' or '!');
        result.Append(beginsSentence ? char.ToUpperInvariant(name[0]) + name[1..] : name);
    }

    /// <summary>An adjective at the beginning of a name, as in "Vereinigte Staaten", gets another ending after an article.</summary>
    private static string Weaken(string name)
    {
        var space = name.IndexOf(' ', StringComparison.Ordinal);
        return space > 0 && name[space - 1] == 'e' ? name.Insert(space, "n") : name;
    }

    [GeneratedRegex(@"\{(?<word>[^{}:]+)(:(?<form>[a-z]+))?\}")]
    private static partial Regex Placeholder();
}

using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class PhrasesTests
{
    private static readonly CountryDefinition Poland = Country("Polen", NameForm.Plain);
    private static readonly CountryDefinition Iraq = Country("Irak", NameForm.Masculine);
    private static readonly CountryDefinition Turkey = Country("Türkei", NameForm.Feminine);
    private static readonly CountryDefinition Saar = Country("Saargebiet", NameForm.Neuter);
    private static readonly CountryDefinition States = Country("Vereinigte Staaten", NameForm.Plural);

    [Fact]
    public void Names_get_their_article_and_ending()
    {
        CountryDefinition[] countries = [Poland, Iraq, Turkey, Saar, States];

        Assert.Equal(["Polen", "der Irak", "die Türkei", "das Saargebiet", "die Vereinigten Staaten"], countries.Select(Phrases.Nominative));
        Assert.Equal(["Polen", "dem Irak", "der Türkei", "dem Saargebiet", "den Vereinigten Staaten"], countries.Select(Phrases.Dative));
        Assert.Equal(["Polen", "den Irak", "die Türkei", "das Saargebiet", "die Vereinigten Staaten"], countries.Select(Phrases.Accusative));
    }

    [Theory]
    [InlineData("{country} {hilft|helfen} {partner:dat}.", "Polen hilft der Türkei.", "Die Vereinigten Staaten helfen dem Irak.")]
    [InlineData("Not in {country:dat}.", "Not in Polen.", "Not in den Vereinigten Staaten.")]
    [InlineData("Hilfe von {partner:dat} kommt.", "Hilfe von der Türkei kommt.", "Hilfe vom Irak kommt.")]
    [InlineData("In {partner:dat} regnet es.", "In der Türkei regnet es.", "Im Irak regnet es.")]
    [InlineData("Reise {partner:to}.", "Reise in die Türkei.", "Reise in den Irak.")]
    [InlineData("Reise {country:to}.", "Reise nach Polen.", "Reise in die Vereinigten Staaten.")]
    [InlineData("Ruhe. {partner} {ist|sind:partner} still.", "Ruhe. Die Türkei ist still.", "Ruhe. Der Irak ist still.")]
    [InlineData("Alles in {province} über {partner:acc}", "Alles in Posen über die Türkei", "Alles in Posen über den Irak")]
    public void Placeholders_are_filled(string text, string first, string second)
    {
        Assert.Equal(first, Phrases.Fill(text, Poland, Turkey, "Posen"));
        Assert.Equal(second, Phrases.Fill(text, States, Iraq, "Posen"));
    }

    private static CountryDefinition Country(string name, NameForm form) => TestWorld.Create().Countries[0] with { Name = name, Form = form };
}

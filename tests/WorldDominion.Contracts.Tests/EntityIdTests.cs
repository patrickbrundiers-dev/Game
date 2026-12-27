using WorldDominion.Contracts;

namespace WorldDominion.Contracts.Tests;

public class EntityIdTests
{
    [Theory]
    [InlineData("country.germany")]
    [InlineData("country.san-marino")]
    public void Valid_country_ids_are_kept(string text) => Assert.Equal(text, new CountryId(text).ToString());

    [Theory]
    [InlineData("")]
    [InlineData("country.")]
    [InlineData("germany")]
    [InlineData("province.germany")]
    [InlineData("country.Germany")]
    [InlineData("country.österreich")]
    [InlineData("country.a b")]
    public void Invalid_country_ids_are_rejected(string text) => Assert.Throws<ArgumentException>(() => new CountryId(text));

    [Fact]
    public void Province_ids_need_their_own_prefix() => Assert.Throws<ArgumentException>(() => new ProvinceId("country.a"));

    [Fact]
    public void Ids_sort_by_their_text()
    {
        Assert.True(new ProvinceId("province.a") < new ProvinceId("province.b"));
        Assert.True(new CountryId("country.b") >= new CountryId("country.a"));
    }

    [Fact]
    public void Game_time_converts_from_dates()
    {
        Assert.Equal(new GameTime(25), GameTime.FromDateTime(new DateTime(1933, 2, 2, 1, 0, 0)));
        Assert.Throws<ArgumentException>(() => GameTime.FromDateTime(new DateTime(1933, 2, 1, 0, 30, 0)));
    }
}

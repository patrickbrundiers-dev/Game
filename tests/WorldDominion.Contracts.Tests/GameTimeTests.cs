using System.Globalization;
using WorldDominion.Contracts;

namespace WorldDominion.Contracts.Tests;

public class GameTimeTests
{
    [Fact]
    public void Campaign_begins_in_1933_and_has_no_planned_end()
    {
        Assert.Equal(new DateTime(1933, 2, 1), GameTime.Start.ToDateTime());
        Assert.Equal(new DateTime(9999, 12, 31, 23, 0, 0), GameTime.End.ToDateTime());
        Assert.Equal("2200-01-01 00:00", GameTime.FromDateTime(new DateTime(2200, 1, 1)).ToString());
    }

    [Theory]
    [InlineData(24, "1933-02-02 00:00")]
    [InlineData((1064 + 31 + 28) * 24, "1936-02-29 00:00")] // 1936 is a leap year.
    [InlineData(365 * 24, "1934-02-01 00:00")]
    public void Hours_map_to_the_calendar(long hours, string expected) =>
        Assert.Equal(expected, new GameTime(hours).ToString());

    [Fact]
    public void Values_outside_the_campaign_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameTime(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameTime(GameTime.End.HoursSinceStart + 1));
    }

    [Fact]
    public void Times_are_ordered()
    {
        Assert.True(GameTime.Start < GameTime.End);
        Assert.True(GameTime.End > GameTime.Start);
        Assert.True(GameTime.Start <= new GameTime(0));
        Assert.True(GameTime.Start >= new GameTime(0));
    }

    [Fact]
    public void Text_does_not_depend_on_the_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            culture.DateTimeFormat.TimeSeparator = ".";
            CultureInfo.CurrentCulture = culture;
            Assert.Equal("1933-02-01 00:00", GameTime.Start.ToString());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}

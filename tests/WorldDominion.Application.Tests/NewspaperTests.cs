using WorldDominion.Contracts;

namespace WorldDominion.Application.Tests;

public class NewspaperTests
{
    [Theory]
    [InlineData("1933-02-28", 0)]
    [InlineData("1933-03-01", 1)]
    [InlineData("1933-12-31", 10)]
    [InlineData("1934-02-01", 12)]
    [InlineData("2200-01-01", 3203)]
    public void An_issue_appears_on_the_first_day_of_every_month(string now, int issues) =>
        Assert.Equal(issues, Newspaper.CountIssues(Time("1933-02-01"), Time(now)));

    [Fact]
    public void An_issue_tells_what_happened_in_its_month()
    {
        NewsItem[] news =
        [
            Item("1933-02-28", 90), Item("1933-03-01", 45), Item("1933-03-20", 70), Item("1933-03-31", 50), Item("1933-04-01", 95),
        ];

        var issue = Newspaper.Create(news, Time("1933-02-01"), 2, new("country.x"));

        Assert.Equal((2, Time("1933-03-01"), Time("1933-04-01")), (issue.Number, issue.Month, issue.Appears));
        Assert.Equal(news[2], issue.Lead);
        Assert.Equal([news[3], news[1]], issue.Stories);
        Assert.Empty(issue.Briefs);
    }

    [Fact]
    public void News_about_the_own_country_is_moved_to_the_front()
    {
        NewsItem[] news = [Item("1933-02-10", 60), Item("1933-02-12", 50) with { Second = TestWorld.Blue }];

        Assert.Equal(news[0], Newspaper.Create(news, Time("1933-02-01"), 1, new("country.x")).Lead);
        Assert.Equal(news[1], Newspaper.Create(news, Time("1933-02-01"), 1, TestWorld.Blue).Lead);
    }

    [Fact]
    public void A_busy_month_has_short_news_in_the_order_of_time_and_drops_the_rest()
    {
        NewsItem[] news = [.. Enumerable.Range(1, 28).Select(day => Item($"1933-02-{day:00}", day))];

        var issue = Newspaper.Create(news, Time("1933-02-01"), 1, new("country.x"));

        Assert.Equal(28, issue.Lead!.Importance);
        Assert.Equal([27, 26, 25, 24], issue.Stories.Select(item => item.Importance));
        Assert.Equal([15, 16, 17, 18, 19, 20, 21, 22, 23], issue.Briefs.Select(item => item.Importance));
    }

    [Fact]
    public void A_quiet_month_has_no_news()
    {
        var issue = Newspaper.Create([], Time("1933-02-01"), 1, TestWorld.Red);

        Assert.Null(issue.Lead);
        Assert.Empty(issue.Stories);
        Assert.Throws<ArgumentOutOfRangeException>(() => Newspaper.Create([], Time("1933-02-01"), 0, TestWorld.Red));
    }

    private static NewsItem Item(string date, int importance) => new(Time(date), NewsKind.Peace, importance, TestWorld.Red);

    private static GameTime Time(string date) => GameTime.FromDateTime(DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture));
}

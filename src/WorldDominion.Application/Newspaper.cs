using WorldDominion.Contracts;

namespace WorldDominion.Application;

/// <summary>The world's newspaper about one month. It appears on the first day of the next one.</summary>
/// <param name="Month">The first hour of the month that it is about.</param>
/// <param name="Appears">When it appears.</param>
/// <param name="Number">Number of the issue, starting at 1.</param>
/// <param name="Lead">The most important news, or null if nothing happened.</param>
/// <param name="Stories">More news with a text, the most important first.</param>
/// <param name="Briefs">News of one line, in the order in which it happened.</param>
public sealed record NewspaperIssue(
    GameTime Month, GameTime Appears, int Number, NewsItem? Lead, IReadOnlyList<NewsItem> Stories, IReadOnlyList<NewsItem> Briefs);

/// <summary>Chooses from the news what an issue brings, and where.</summary>
public static class Newspaper
{
    private const int MostStories = 6;

    /// <summary>In quiet months less important news fills the page.</summary>
    private const int LeastStories = 4;
    private const int MostBriefs = 9;

    /// <summary>In busy months news of less importance is not worth more than one line.</summary>
    private const int StoryImportance = 40;

    /// <summary>Readers want to know about their own country.</summary>
    private const int OwnCountryBonus = 12;

    /// <summary>How many issues have appeared until now.</summary>
    /// <param name="start">When the scenario began.</param>
    /// <param name="now">The current time.</param>
    public static int CountIssues(GameTime start, GameTime now) => Math.Max(0, MonthOf(now) - MonthOf(start));

    /// <summary>Puts together an issue.</summary>
    /// <param name="news">All news, oldest first.</param>
    /// <param name="start">When the scenario began.</param>
    /// <param name="number">Number of the issue, starting at 1.</param>
    /// <param name="reader">The country of the player.</param>
    public static NewspaperIssue Create(IReadOnlyList<NewsItem> news, GameTime start, int number, CountryId reader)
    {
        ArgumentNullException.ThrowIfNull(news);
        ArgumentOutOfRangeException.ThrowIfLessThan(number, 1);
        var (month, next) = (BeginOf(MonthOf(start) + number - 1), BeginOf(MonthOf(start) + number));
        NewsItem[] sorted = [.. news.Where(item => item.Time >= month && item.Time < next)
            .OrderByDescending(item => item.Importance + (item.First == reader || item.Second == reader ? OwnCountryBonus : 0))
            .ThenBy(item => item.Time)];
        NewsItem[] stories = [.. sorted.Skip(1).TakeWhile((item, index) => index < LeastStories || item.Importance >= StoryImportance).Take(MostStories)];
        return new NewspaperIssue(
            month,
            next,
            number,
            sorted.FirstOrDefault(),
            stories,
            [.. sorted.Skip(1 + stories.Length).Take(MostBriefs).OrderBy(item => item.Time)]);
    }

    private static int MonthOf(GameTime time)
    {
        var date = time.ToDateTime();
        return (date.Year * 12) + date.Month - 1;
    }

    private static GameTime BeginOf(int month)
    {
        var date = new DateTime(month / 12, (month % 12) + 1, 1);
        return date < GameTime.End.ToDateTime() ? GameTime.FromDateTime(date) : GameTime.End;
    }
}

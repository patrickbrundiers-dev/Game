using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Keeps what the world talks about, so that all old newspapers can be read again.</summary>
internal static class NewsDesk
{
    /// <summary>Conquests are never more important than this. Wars and surrenders make the great headlines.</summary>
    private const int MostForConquests = 49;

    /// <summary>Every great power that has to do with it makes news more important.</summary>
    private const int GreatPowerBonus = 8;

    public static void Record(GameState state, GameEvent happened)
    {
        var item = happened switch
        {
            EventDecided { Event: var open } decided => new NewsItem(
                happened.Time, NewsKind.Event, decided.Importance, open.Country, open.Partner, open.Event.Value, decided.Choice, open.Province),
            WarDeclared war => Weigh(state, new(war.Time, NewsKind.War, 75, war.Attacker, war.Defender)),
            WarJoined joined => Weigh(state, new(joined.Time, NewsKind.WarJoined, 55, joined.Country, joined.Enemy, joined.Supported.Value)),
            CountrySurrendered surrender => Weigh(state, new(surrender.Time, NewsKind.Surrender, 80, surrender.Country, surrender.Victor)),
            PeaceSettled { IsLoserAlive: true } peace => new(peace.Time, NewsKind.PeaceDictated, 60, peace.Loser, peace.Victor),
            PeaceMade peace => Weigh(state, new(peace.Time, NewsKind.Peace, 70, peace.First, peace.Second)),
            TreatySigned { Treaty: var treaty } => Weigh(state, treaty.Kind switch
            {
                TreatyKind.Alliance => new(happened.Time, NewsKind.Alliance, 40, treaty.First, treaty.Second),
                TreatyKind.Guarantee => new(happened.Time, NewsKind.Guarantee, 30, treaty.First, treaty.Second),
                _ => new(happened.Time, NewsKind.Pact, 30, treaty.First, treaty.Second),
            }),
            TreatyCancelled cancelled => Weigh(state, new(cancelled.Time, NewsKind.TreatyCancelled, 30, cancelled.By, cancelled.Partner)),
            CountryLiberated liberated => new(liberated.Time, NewsKind.Liberation, 70, liberated.Country, liberated.By),
            CountryRestored restored => new(restored.Time, NewsKind.Independence, 75, restored.Country, restored.From),
            ProvinceTransferred transfer => new(transfer.Time, NewsKind.Transfer, 60, transfer.To, transfer.From, transfer.Province.Value),
            TechnologyLearned { IsFirst: true } learned => new(learned.Time, NewsKind.Technology, 42, learned.Country, null, learned.Technology.Value),
            _ => null,
        };
        if (item is not null)
        {
            state.Events.News.Add(item);
        }
        else if (happened is ProvinceCaptured capture)
        {
            AddConquest(state.Events.News, capture);
        }
    }

    /// <summary>Counts the conquests of one country from another within a month as one piece of news.</summary>
    private static void AddConquest(List<NewsItem> news, ProvinceCaptured capture)
    {
        var date = capture.Time.ToDateTime();
        var month = GameTime.FromDateTime(new DateTime(date.Year, date.Month, 1));
        for (var i = news.Count - 1; i >= 0 && news[i].Time >= month; i--)
        {
            if (news[i].Kind == NewsKind.Conquest && news[i].First == capture.By && news[i].Second == capture.From)
            {
                news[i] = news[i] with { Number = news[i].Number + 1, Importance = Weigh(news[i].Number + 1) };
                return;
            }
        }

        news.Add(new NewsItem(capture.Time, NewsKind.Conquest, Weigh(1), capture.By, capture.From, Number: 1));

        static int Weigh(int provinces) => Math.Min(20 + (provinces * 3), MostForConquests);
    }

    private static NewsItem Weigh(GameState state, NewsItem item)
    {
        var powers = state.GreatPowers(null);
        var count = new[] { item.First, item.Second!.Value }.Count(country => powers.Contains(state.World.IndexOf(country)));
        return item with { Importance = Math.Min(100, item.Importance + (count * GreatPowerBonus)) };
    }
}

using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Events, decisions about them, their consequences, and the news.</summary>
public class EventTests
{
    private const int Day = 24;
    private const int Year = 365 * Day;

    private static readonly WorldEventId Main = new("event.main");
    private static readonly WorldEventId Next = new("event.next");

    private WorldData _data = Data();

    [Fact]
    public void An_event_with_a_date_happens_once_and_waits_for_the_player()
    {
        var game = Start(Dated([Choice(5), Choice(1)], from: 3 * Day));

        Run(game, 2 * Day);
        Assert.Empty(game.EventsOfPlayer);
        Run(game, Day);

        var info = Assert.Single(game.EventsOfPlayer);
        Assert.Equal((Main, Red, new GameTime((13 * Day) + 1)), (info.Open.Event, info.Open.Country, info.Open.Ends));
        Assert.Equal((CommandResult.Accepted, CommandResult.Accepted, 0), (info.Choices[0], info.Choices[1], info.Default));
        Assert.Contains(new EventOccurred(new((3 * Day) + 1), info.Open), game.TakeEvents());

        Assert.Equal(CommandResult.InvalidValue, game.Execute(new DecideEvent(Red, Main, 2)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new DecideEvent(Red, Main, -1)));
        Assert.Equal(CommandResult.NoSuchEvent, game.Execute(new DecideEvent(Blue, Main, 0)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new DecideEvent(Red, Main, 1)));
        Assert.Equal(CommandResult.NoSuchEvent, game.Execute(new DecideEvent(Red, Main, 1)));
        Assert.Contains(game.TakeEvents(), happened => happened is EventDecided { Choice: 1 });

        Run(game, Year);
        Assert.Empty(game.EventsOfPlayer);
        var item = Assert.Single(game.News);
        Assert.Equal((NewsKind.Event, "event.main", 1), (item.Kind, item.Subject, item.Number));
    }

    [Fact]
    public void Without_a_decision_the_most_likely_choice_is_taken()
    {
        var game = Start(Dated([Choice(1), Choice(5)]));

        Run(game, 10 * Day);
        Assert.Single(game.EventsOfPlayer);
        Run(game, Day);

        Assert.Empty(game.EventsOfPlayer);
        Assert.Contains(game.TakeEvents(), happened => happened is EventDecided { Choice: 1 });
    }

    [Fact]
    public void The_computer_decides_at_once_and_never_takes_a_choice_without_weight()
    {
        var game = Start(Dated([Choice(0), Choice(1)], Blue));

        Run(game, 3 * Day);

        Assert.Empty(game.EventsOfPlayer);
        Assert.Contains(game.TakeEvents(), happened => happened is EventDecided { Choice: 1, Event.Country.Value: "country.b" });
    }

    [Fact]
    public void Events_without_choices_are_only_news()
    {
        var game = Start(Dated([]));

        Run(game, Day);

        Assert.Empty(game.EventsOfPlayer);
        Assert.Equal(new NewsItem(new(Day + 1), NewsKind.Event, 60, Red, null, "event.main", -1), Assert.Single(game.News));
    }

    [Theory]
    [InlineData(EventConditionKind.Peace, 0, true)]
    [InlineData(EventConditionKind.War, 0, false)]
    [InlineData(EventConditionKind.Factories, 20, true)]
    [InlineData(EventConditionKind.Factories, 21, false)]
    [InlineData(EventConditionKind.FewFactories, 20, true)]
    [InlineData(EventConditionKind.FewFactories, 19, false)]
    [InlineData(EventConditionKind.Occupier, 0, false)]
    [InlineData(EventConditionKind.Money, 10_000, false)]
    [InlineData(EventConditionKind.LittleMoney, 10_000, true)]
    public void Conditions_decide_whether_an_event_happens(EventConditionKind kind, int value, bool happens)
    {
        var game = Start(Dated([Choice(1)]) with { Conditions = [new(kind, value)] });

        Run(game, 2 * Day);

        Assert.Equal(happens, game.EventsOfPlayer.Any());
    }

    [Theory]
    [InlineData(EventConditionKind.PartnerPeace, true)]
    [InlineData(EventConditionKind.PartnerWar, false)]
    [InlineData(EventConditionKind.NotAllied, true)]
    [InlineData(EventConditionKind.Allied, false)]
    public void The_other_country_has_to_fit_as_well(EventConditionKind kind, bool happens)
    {
        var game = Start(Dated([Choice(1)], partner: Blue) with { Conditions = [new(kind)] });

        Run(game, 2 * Day);

        Assert.Equal(happens, game.EventsOfPlayer.Any());
    }

    [Fact]
    public void Money_and_gifts_are_counted_in_daily_incomes()
    {
        var game = Start(Dated([Choice(1), Choice(1, new EventEffect(EventEffectKind.Gift, 5)), Choice(1, new EventEffect(EventEffectKind.Money, 40))], partner: Blue));
        Run(game, Day);
        var income = Assert.Single(game.EventsOfPlayer).DailyIncome;
        Assert.True(income > 0);
        var saved = game.CreateSnapshot();
        GameSimulation With(long money) => Continue(saved with { Economies = [.. saved.Economies.Select(economy => economy with { Money = money })] });

        game = With(5 * income);
        Assert.Equal(CommandResult.Accepted, game.Execute(new DecideEvent(Red, Main, 1)));
        Assert.Equal((0, 10 * income), (Money(game, Red), Money(game, Blue)));

        game = With(0);
        Assert.Equal(CommandResult.Accepted, game.Execute(new DecideEvent(Red, Main, 2)));
        Assert.Equal(40 * income, Money(game, Red));

        game = With((5 * income) - 1);
        Assert.Equal(CommandResult.TooExpensive, game.EventsOfPlayer.Single().Choices[1]);
        Assert.Equal(CommandResult.TooExpensive, game.Execute(new DecideEvent(Red, Main, 1)));
    }

    [Fact]
    public void Provinces_can_grow_and_suffer()
    {
        var game = Start(Dated(
        [
            Choice(1, new EventEffect(EventEffectKind.Population, -100), new EventEffect(EventEffectKind.Factories, 2), new EventEffect(EventEffectKind.Damage, 300)),
        ]) with
        { Place = EventPlace.Capital });
        Run(game, Day);
        var (people, factories) = (game.World.GetPopulation(Province(0)), game.World.GetIndustry(Province(0)));
        Assert.Equal(Province(0), Assert.Single(game.EventsOfPlayer).Open.Province);

        game.Execute(new DecideEvent(Red, Main, 0));

        Assert.Equal((people - (people / 1000 * 100), factories + 2), (game.World.GetPopulation(Province(0)), game.World.GetIndustry(Province(0))));
        Assert.Equal(300, Assert.Single(game.CreateSnapshot().Damage).Permille);
    }

    [Fact]
    public void Improvements_end_after_their_time()
    {
        var game = Start(Dated([Choice(1, new EventEffect(EventEffectKind.Improvement, 50, 10, ResearchEffectKind.Industry))]));
        Run(game, Day);
        var before = game.GetCountry(Red).Economy.DailyOutput;

        game.Execute(new DecideEvent(Red, Main, 0));

        Assert.Equal(before * 3 / 2, game.GetCountry(Red).Economy.DailyOutput);
        Assert.Equal(new TemporaryImprovement(Red, ResearchEffectKind.Industry, 50, new((11 * Day) + 1), Main), Assert.Single(game.GetTemporaryImprovements(Red)));
        Assert.Empty(game.GetTemporaryImprovements(Blue));

        // It goes on in a loaded game and ends there as well.
        game = Continue(game.CreateSnapshot());
        Assert.Equal(before * 3 / 2, game.GetCountry(Red).Economy.DailyOutput);
        Run(game, 10 * Day);
        Assert.Equal(before, game.GetCountry(Red).Economy.DailyOutput);
        Assert.Empty(game.GetTemporaryImprovements(Red));
    }

    [Theory]
    [InlineData(1, RelationReasonKind.Favoured)]
    [InlineData(-1, RelationReasonKind.Offended)]
    public void Others_remember_how_a_country_decided(int amount, RelationReasonKind kind)
    {
        var game = Start(Dated([Choice(1, new EventEffect(EventEffectKind.Relation, amount))], partner: Blue));
        Run(game, Day);

        game.Execute(new DecideEvent(Red, Main, 0));

        var reason = Assert.Single(game.GetRelation(Blue, Red).Reasons, reason => reason.Kind == kind);
        Assert.Equal(amount > 0, reason.Points > 0);
        Run(game, 9 * Year);
        Assert.DoesNotContain(game.GetRelation(Blue, Red).Reasons, reason => reason.Kind == kind);
    }

    [Fact]
    public void Decisions_can_lead_to_guarantees_and_wars()
    {
        var definition = Dated([Choice(1), Choice(0, new EventEffect(EventEffectKind.Guarantee)), Choice(0, new EventEffect(EventEffectKind.War))], partner: Blue);
        var game = Start(definition);
        Run(game, Day);
        var other = Continue(game.CreateSnapshot());

        game.Execute(new DecideEvent(Red, Main, 1));
        Assert.Contains(game.CreateSnapshot().Treaties, treaty => treaty is { Kind: TreatyKind.Guarantee, First.Value: "country.r", Second.Value: "country.b" });

        other.Execute(new DecideEvent(Red, Main, 2));
        Assert.True(other.IsAtWar(Red, Blue));

        // A treaty that forbids the war forbids the choice, too.
        var pact = Start(Data(definition) with { Treaties = [new(TreatyKind.NonAggression, Blue, Red, GameTime.Start, new(Year))] });
        Run(pact, Day);
        Assert.Equal(CommandResult.TreatyInForce, pact.Execute(new DecideEvent(Red, Main, 2)));
        Assert.Single(pact.EventsOfPlayer);
    }

    [Fact]
    public void A_decision_can_bring_about_an_event_in_the_other_country()
    {
        var game = Start(
            Dated([Choice(1, new EventEffect(EventEffectKind.Event, Days: 5, Next: Next))], Blue, Red),
            Dated([Choice(1)]) with { Id = Next, Trigger = EventTrigger.Decision, Country = null, From = null, Partner = EventPartner.Named });

        Run(game, 3 * Day);
        Assert.Empty(game.EventsOfPlayer);
        game = Continue(game.CreateSnapshot());
        Run(game, 5 * Day);

        var info = Assert.Single(game.EventsOfPlayer);
        Assert.Equal((Next, Red, Blue), (info.Open.Event, info.Open.Country, info.Open.Partner!.Value));
    }

    [Fact]
    public void Chance_follows_the_seed_and_respects_the_pause()
    {
        var definition = Dated([]) with { Trigger = EventTrigger.Chance, Country = null, From = null, Weight = 1, PauseYears = 2 };

        string Play(long seed)
        {
            var game = Start(Data() with { Events = new EventRules(100, 10, [definition]) }, seed);
            Run(game, 3 * Year);
            game = Continue(game.CreateSnapshot());
            Run(game, 3 * Year);
            Assert.NotEmpty(game.News);
            foreach (var times in game.News.GroupBy(item => item.First, item => item.Time.HoursSinceStart))
            {
                Assert.All(times.Zip(times.Skip(1)), pair => Assert.True(pair.Second - pair.First >= 2 * Year));
            }

            return string.Join(' ', game.News.Select(item => $"{item.First} {item.Time}"));
        }

        Assert.Equal(Play(7), Play(7));
        Assert.NotEqual(Play(7), Play(8));
    }

    [Theory]
    [InlineData(EventPartner.Neighbour, "country.b")]
    [InlineData(EventPartner.Rival, null)]
    [InlineData(EventPartner.Friend, "country.g")]
    public void The_other_country_is_found(EventPartner partner, string? expected)
    {
        var game = Start(Data(Dated([Choice(1)]) with { Partner = partner }) with { Treaties = [new(TreatyKind.Alliance, Green, Red, GameTime.Start, null)] });

        Run(game, Day);

        Assert.Equal(expected, game.EventsOfPlayer.SingleOrDefault()?.Open.Partner?.Value);
    }

    [Fact]
    public void Old_saves_do_not_get_all_events_of_the_past_at_once()
    {
        var game = Start(Dated([Choice(1)], from: 2 * Day), Dated([Choice(1)], from: 20 * Day) with { Id = Next });
        Run(game, Day);
        var old = game.CreateSnapshot() with { Events = null, Time = new((10 * Day) + 1) };

        game = Continue(old);
        Run(game, 5 * Day);
        Assert.Empty(game.EventsOfPlayer);
        Run(game, 5 * Day);

        Assert.Equal(Next, Assert.Single(game.EventsOfPlayer).Open.Event);
    }

    [Fact]
    public void Saves_that_do_not_fit_are_refused_but_lost_events_are_only_dropped()
    {
        var game = Start(Dated([Choice(1)]));
        Run(game, Day);
        var saved = game.CreateSnapshot();
        var events = saved.Events!;

        var without = new GameSimulation(Data(), saved);
        Assert.Empty(without.EventsOfPlayer);
        Assert.Empty(without.News);

        foreach (var broken in new[]
        {
            events with { Open = [.. events.Open, .. events.Open] },
            events with { Open = [events.Open[0] with { Country = new("country.x") }] },
            events with { Planned = [new(Main, Red, new("country.x"), new(Year))] },
            events with { Past = [new(Main, Red, new(Year))] },
            events with { Improvements = [new(new("country.x"), ResearchEffectKind.Industry, 5, new(Year), Main)] },
            events with { News = [new(new(Year), NewsKind.Peace, 60, Red, Blue)] },
        })
        {
            Assert.Throws<ArgumentException>(() => Continue(saved with { Events = broken }));
        }
    }

    [Fact]
    public void Wars_and_conquests_are_news_and_small_news_is_forgotten()
    {
        var game = new GameSimulation(Create("RRBBBBB", [(Tank, 1), (Tank, 1)]), Red);
        game.Execute(new DeclareWar(Red, Blue));
        game.Execute(new MoveDivision(Red, new(1), Province(4)));
        for (var day = 0; day < 25 && game.World.GetController(Province(4)) != Red; day++)
        {
            Run(game, Day);
        }

        Assert.Contains(game.News, item => item is { Kind: NewsKind.War, First.Value: "country.r", Second.Value: "country.b" });
        var conquest = Assert.Single(game.News, item => item.Kind == NewsKind.Conquest);
        Assert.Equal((Red, Blue, 3), (conquest.First, conquest.Second!.Value, conquest.Number));

        Run(game, 4 * Year);
        Assert.DoesNotContain(game.News, item => item.Kind == NewsKind.Conquest && item.Time == conquest.Time);
        Assert.Contains(game.News, item => item.Kind == NewsKind.War);
    }

    private static EventChoice Choice(int weight, params EventEffect[] effects) => new("Wahl", "So kam es.", weight, effects);

    private static WorldEventDefinition Dated(EventChoice[] choices, CountryId? country = null, CountryId? partner = null, int from = Day) => new(
        Main, "Titel", "Text", EventTrigger.Date, country ?? Red, partner is null ? EventPartner.None : EventPartner.Named, partner, EventPlace.None,
        new(from), null, 0, 0, 60, [], choices);

    private static WorldData Data(params WorldEventDefinition[] events) =>
        Create("RRBBGG", [], i => i < 2 ? 10 : 5) with { Events = new EventRules(0, 10, events) };

    private GameSimulation Start(params WorldEventDefinition[] events) => Start(Data(events));

    /// <summary>Events happen in the first hour of a day. The game begins after it, so that every full day brings the next ones.</summary>
    private GameSimulation Start(WorldData data, long seed = 0)
    {
        _data = data;
        var game = new GameSimulation(data, Red, seed);
        Run(game, 1);
        return game;
    }

    /// <summary>Loads a saved game in the world of the test.</summary>
    private GameSimulation Continue(GameSnapshot snapshot) => new(_data, snapshot);

    private static void Run(GameSimulation game, int hours) => game.Advance(hours);

    private static long Money(GameSimulation game, CountryId country) =>
        game.CreateSnapshot().Economies.Single(economy => economy.Country == country).Money;
}

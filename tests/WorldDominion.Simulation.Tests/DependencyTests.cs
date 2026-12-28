using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Colonies that become countries, and countries that depend on others.</summary>
public class DependencyTests
{
    private const int Day = 24;
    private const int Month = 30 * Day;
    private const int Year = 365 * Day;
    private static readonly CountryId Yellow = Country('Y');
    private static readonly CountryId Native = Country('N');

    [Fact]
    public void A_colony_belongs_to_its_ruler_like_a_homeland_until_it_becomes_a_country()
    {
        var game = new GameSimulation(Colony("RRRB", 1, 2), Red);

        Assert.True(game.IsColony(Native));
        Assert.Equal((3, 0), (game.GetCountry(Red).ProvinceCount, game.GetCountry(Native).ProvinceCount));
        Assert.DoesNotContain(Kinds(game, Blue, Red), kind => kind == RelationReasonKind.Conqueror);
        var movement = Assert.Single(game.Unrest);
        Assert.Equal((Native, Red, true), (movement.Country, movement.Occupier, movement.IsColony));

        Assert.Equal(CommandResult.Accepted, game.Execute(new ReleaseCountry(Red, Native, false)));

        Assert.False(game.IsColony(Native));
        Assert.Equal([Red, Native, Native, Blue], Enumerable.Range(0, 4).Select(i => game.World.GetOwner(Province(i))));
        Assert.Contains(new CountryFounded(game.CurrentTime, Native, Red, true), game.TakeEvents());
        Assert.Contains(RelationReasonKind.Favoured, Kinds(game, Native, Red));
        Assert.Contains(game.Divisions, division => division.Owner == Native);
        Assert.Contains(game.News, item => item is { Kind: NewsKind.Decolonisation, First.Value: "country.n", Second.Value: "country.r" });
        Assert.Equal(CommandResult.TreatyInForce, game.Execute(new DeclareWar(Red, Native)));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new ReleaseCountry(Red, Native, false)));
    }

    [Fact]
    public void A_movement_demands_independence_and_frees_its_country_when_the_plan_says_so()
    {
        var game = new GameSimulation(Colony("RRRB", 1, 2), Red);

        Run(game, 7 * Year);
        Assert.Contains(game.TakeEvents(), happened => happened is IndependenceDemanded { Country.Value: "country.n", Ruler.Value: "country.r" });
        Assert.InRange(Assert.Single(game.Unrest).Percent, 60, 75);

        // The player never gives in, so it takes longer than the ten years of the plan.
        Run(game, 3 * Year);
        Assert.True(game.IsColony(Native));
        Run(game, 2 * Year);
        Assert.Contains(game.TakeEvents(), happened => happened is CountryFounded { Country.Value: "country.n", IsReleased: false });
        Assert.Contains(RelationReasonKind.Offended, Kinds(game, Native, Red));
        Assert.Equal(2, game.GetCountry(Native).ProvinceCount);
    }

    [Fact]
    public void The_computer_lets_a_colony_go_before_it_frees_itself()
    {
        var game = new GameSimulation(Colony("RRRB", 1, 2), Blue);

        Run(game, 11 * Year);

        var founded = Assert.Single(game.TakeEvents().OfType<CountryFounded>());
        Assert.Equal((Native, Red, true), (founded.Country, founded.From, founded.IsReleased));
        Assert.InRange(founded.Time.HoursSinceStart, 9 * Year, 11 * Year);
    }

    [Fact]
    public void A_garrison_slows_a_movement_down_and_no_colony_goes_before_the_order_begins()
    {
        // The garrison stands in the colony. One division is enough for so few people.
        var free = new GameSimulation(Colony("RRRB", 1, 2), Red);
        var guarded = new GameSimulation(Colony("RRRB", [(Foot, 1)], 1, 2), Red);
        Run(free, 5 * Year);
        Run(guarded, 5 * Year);
        Assert.InRange(Assert.Single(guarded.Unrest).Percent, 20, Assert.Single(free.Unrest).Percent - 15);

        var early = new GameSimulation(Colony("RRRB", 1, 2) with { Order = new WorldOrder(new GameTime(15 * Year), 0) }, Red);
        Run(early, 14 * Year);
        Assert.Equal(99, Assert.Single(early.Unrest).Percent);
        Run(early, Year + (2 * Month));
        Assert.False(early.IsColony(Native));
    }

    [Fact]
    public void A_colony_can_get_a_government_that_still_depends_on_its_ruler()
    {
        var data = Colony("RRRB", 1, 2);
        var game = new GameSimulation(data, Red);
        Assert.Equal(CommandResult.NotYourProvince, game.CheckDependency(new ReleaseCountry(Blue, Native, true)));

        Assert.Equal(CommandResult.Accepted, game.Execute(new ReleaseCountry(Red, Native, true)));

        var dependency = Assert.Single(game.Dependencies);
        Assert.Equal((Native, Red), (dependency.Subject, dependency.Overlord));
        Assert.Contains(new Treaty(TreatyKind.Alliance, Native, Red, null), game.CreateSnapshot().Treaties);

        // An angry people wants all or nothing.
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var angry = new GameSimulation(data, start with { Unrest = [new(Native, 700)] });
        Assert.Equal(CommandResult.TooRestive, angry.Execute(new ReleaseCountry(Red, Native, true)));
        Assert.Equal(CommandResult.Accepted, angry.Execute(new ReleaseCountry(Red, Native, false)));
    }

    [Fact]
    public void A_conquered_country_can_be_released_as_well()
    {
        var data = Create("RRBBG", []);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select(owner => owner.Country == Blue ? new ProvinceOwner(owner.Province, Red) : owner)],
        });

        Assert.Equal(CommandResult.Accepted, game.Execute(new ReleaseCountry(Red, Blue, true)));

        Assert.Equal((2, Blue), (game.GetCountry(Blue).ProvinceCount, Assert.Single(game.Dependencies).Subject));
        Assert.Contains(new CountryLiberated(game.CurrentTime, Blue, Red), game.TakeEvents());
    }

    [Fact]
    public void A_dependent_country_has_no_foreign_policy_but_follows_into_war_and_peace()
    {
        var game = new GameSimulation(Dependent("RRBBGGYY", 0), Blue);

        Assert.Equal(CommandResult.Dependent, game.Execute(new DeclareWar(Blue, Green)));
        Assert.Equal(CommandResult.Dependent, game.Execute(new GiveGuarantee(Blue, Green)));
        Assert.Equal(CommandResult.Dependent, game.Execute(new MakeOffer(Blue, Green, OfferKind.Alliance)));
        Assert.Equal(CommandResult.Dependent, game.Execute(new MakeOffer(Green, Blue, OfferKind.NonAggression)));
        Assert.Equal(CommandResult.Dependent, game.Execute(new CancelTreaty(Blue, Red, TreatyKind.Alliance)));
        Assert.Equal(CommandResult.Dependent, game.Execute(new CancelTreaty(Red, Blue, TreatyKind.Alliance)));
        Assert.Equal(CommandResult.TreatyInForce, game.Execute(new DeclareWar(Red, Blue)));

        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareWar(Red, Green)));
        Assert.True(game.IsAtWar(Blue, Green));
        Assert.Contains(game.TakeEvents(), happened => happened is WarJoined { Country.Value: "country.b", Supported.Value: "country.r" });

        Assert.Equal(CommandResult.Dependent, game.Execute(new MakeOffer(Blue, Green, OfferKind.StatusQuoPeace)));
        Assert.Equal(CommandResult.Dependent, game.Execute(new MakeOffer(Green, Blue, OfferKind.StatusQuoPeace)));
        game.Execute(new MakeOffer(Green, Red, OfferKind.StatusQuoPeace));
        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerOffer(Red, Green, OfferKind.StatusQuoPeace, true)));
        Assert.Empty(game.CreateSnapshot().Wars);
    }

    [Fact]
    public void Whoever_attacks_a_dependent_country_fights_its_protector_too()
    {
        var game = new GameSimulation(Dependent("RRBBGGYY", 0), Yellow);

        game.Execute(new DeclareWar(Green, Blue));

        Assert.True(game.IsAtWar(Green, Blue) && game.IsAtWar(Green, Red));

        // Nobody can attack it in spite of a treaty with its protector.
        var bound = new GameSimulation(
            Dependent("RRBBGGYY", 0, new TreatyDefinition(TreatyKind.NonAggression, Green, Red, GameTime.Start, null)), Yellow);
        Assert.Equal(CommandResult.TreatyInForce, bound.Execute(new DeclareWar(Green, Blue)));
    }

    [Theory]
    [InlineData(0, 25)]
    [InlineData(600, 10)]
    public void A_dependent_country_pays_less_the_more_it_decides_itself(int autonomy, int percent)
    {
        var game = new GameSimulation(Dependent("RRBBGG", autonomy, industry: _ => 4), Red);

        Run(game, 2 * Day);

        var (subject, overlord) = (game.GetCountry(Blue).Economy.Budget, game.GetCountry(Red).Economy.Budget);
        Assert.Equal(percent, Assert.Single(game.Dependencies).TributePercent);
        Assert.True(subject.Taxes > 0);
        Assert.Equal(-subject.Taxes * percent / 100, subject.Reparations);
        Assert.Equal(-subject.Reparations, overlord.Reparations);
    }

    [Fact]
    public void Autonomy_grows_until_the_country_is_free_unless_troops_stand_there()
    {
        var game = new GameSimulation(Dependent("RRBBGG", 990), Red);
        Run(game, 13 * Month);
        Assert.Contains(game.TakeEvents(), happened => happened is DependencyEnded { Reason: DependencyEnd.Grown });
        Assert.Empty(game.Dependencies);
        Assert.DoesNotContain(game.CreateSnapshot().Treaties, treaty => treaty.Kind == TreatyKind.Alliance);

        var data = Dependent("RRBBGG", 500) with { Divisions = [new(new(1), "1.", "1.", Foot, Red, Province(1))] };
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var held = new GameSimulation(data, start with { Divisions = [start.Divisions[0] with { Location = Province(2) }] });
        Run(held, 13 * Month);
        Assert.InRange(Assert.Single(held.Dependencies).Autonomy, 480, 499);
    }

    [Fact]
    public void A_dependent_country_breaks_free_or_is_let_go()
    {
        var weak = new GameSimulation(Dependent("RRBBGG", 499), Blue);
        Assert.Equal(CommandResult.TooLittleAutonomy, weak.Execute(new BreakFree(Blue)));
        Assert.Equal(CommandResult.NoSuchTreaty, weak.Execute(new BreakFree(Green)));
        Assert.Equal(CommandResult.NotYourSubject, weak.Execute(new ReleaseSubject(Green, Blue)));

        var strong = new GameSimulation(Dependent("RRBBGG", 500), Blue);
        Assert.Equal(CommandResult.Accepted, strong.Execute(new BreakFree(Blue)));
        Assert.Empty(strong.Dependencies);
        Assert.Contains(RelationReasonKind.BrokenTreaty, Kinds(strong, Red, Blue));

        Assert.Equal(CommandResult.Accepted, weak.Execute(new ReleaseSubject(Red, Blue)));
        Assert.Empty(weak.Dependencies);
        Assert.Contains(RelationReasonKind.Favoured, Kinds(weak, Blue, Red));
        Assert.Equal(CommandResult.NotYourSubject, weak.CheckDependency(new ReleaseSubject(Red, Blue)));
    }

    [Fact]
    public void The_computer_breaks_free_from_a_weak_overlord()
    {
        var game = new GameSimulation(Dependent("RRBBGG", 600) with
        {
            Divisions = [new(new(1), "1.", "1.", Foot, Blue, Province(2)), new(new(2), "2.", "2.", Foot, Red, Province(0))],
        }, Green);

        Run(game, 2 * Month);

        Assert.Contains(game.TakeEvents(), happened => happened is DependencyEnded { Reason: DependencyEnd.Broken });
    }

    [Fact]
    public void Dependent_countries_are_free_when_their_protector_gives_up()
    {
        var data = Dependent("BBRRG", 0) with { Divisions = [new(new(1), "1.", "1.", Tank, Green, Province(4))] };
        var game = new GameSimulation(data, Green);
        game.Execute(new DeclareWar(Green, Red));
        foreach (var target in new[] { 3, 2 })
        {
            game.Execute(new MoveDivision(Green, new(1), Province(target)));
            Run(game, 2 * Day);
        }

        Assert.Contains(game.TakeEvents(), happened => happened is DependencyEnded { Reason: DependencyEnd.Fallen });
        Assert.Empty(game.Dependencies);
    }

    [Fact]
    public void A_running_game_with_colonies_and_dependencies_continues_exactly()
    {
        var data = Colony("RRRBBG", 1, 2) with { Dependencies = [new(Blue, Red, 200)] };
        var running = new GameSimulation(data, Green, seed: 7);
        running.Execute(new ReleaseCountry(Red, Native, true));
        Run(running, 3 * Month);

        var loaded = new GameSimulation(data, running.CreateSnapshot());
        Assert.Equal(Native, loaded.World.GetOwner(Province(1)));
        Assert.False(loaded.IsColony(Native));
        Assert.Equal(2, loaded.Dependencies.Count());
        Run(running, 6 * Month);
        Run(loaded, 6 * Month);
        Assert.Equivalent(running.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    [Fact]
    public void Older_games_get_the_dependencies_of_the_scenario()
    {
        var data = Dependent("RRBBGG", 300);
        var start = new GameSimulation(data, Red).CreateSnapshot();

        Assert.Equal(300, Assert.Single(new GameSimulation(data, start with { Dependencies = null, Treaties = [] }).Dependencies).Autonomy);
        Assert.Empty(new GameSimulation(data, start with { Dependencies = [] }).Dependencies);

        // Whoever fights against each other by then does not become an ally.
        Assert.Empty(new GameSimulation(
            data, start with { Dependencies = null, Treaties = [], Wars = [new(Blue, Red, GameTime.Start)] }).Dependencies);
    }

    [Fact]
    public void Contradictory_dependencies_are_rejected()
    {
        var data = Colony("RRRBBG", 1, 2);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var allied = start with { Treaties = [new(TreatyKind.Alliance, Blue, Red, null)] };

        Assert.Throws<ArgumentException>(() => new GameSimulation(data, start with { Dependencies = [new(Blue, Red, GameTime.Start, 0)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(data, allied with { Dependencies = [new(Blue, Red, GameTime.Start, Dependency.Full)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(data, allied with { Dependencies = [new(Blue, Red, new(5), 0)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(
            data, allied with { Dependencies = [new(Blue, Red, GameTime.Start, 0), new(Red, Blue, GameTime.Start, 0)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(data, start with { Founded = [new(Blue, GameTime.Start)] }));
    }

    private static RelationReasonKind[] Kinds(GameSimulation game, CountryId country, CountryId other) =>
        [.. game.GetRelation(country, other).Reasons.Select(reason => reason.Kind)];

    private static WorldData Colony(string map, params int[] provinces) => Colony(map, [], provinces);

    /// <summary>In some provinces of the map the people want a country of their own, which should exist after ten years.</summary>
    private static WorldData Colony(string map, (UnitTypeId Type, int Province)[] divisions, params int[] provinces)
    {
        var world = Create(map, divisions);
        return world with
        {
            Countries = [.. world.Countries, world.Countries[0] with { Id = Native, Playable = false, CapitalProvince = Province(provinces[0]) }],
            Order = new WorldOrder(GameTime.Start, 0),
            Colonies = [new(Native, GameTime.Start, new GameTime(10 * Year), [.. provinces.Select(Province)])],
        };
    }

    /// <summary>Blue depends on Red.</summary>
    private static WorldData Dependent(string map, int autonomy, TreatyDefinition? treaty = null, Func<int, int>? industry = null) =>
        Create(map, [], industry, null, treaty is null ? [] : [treaty]) with { Dependencies = [new(Blue, Red, autonomy)] };

    private static void Run(GameSimulation game, int hours) =>
        Assert.Equal(hours, game.Advance(hours, TestContext.Current.CancellationToken));
}

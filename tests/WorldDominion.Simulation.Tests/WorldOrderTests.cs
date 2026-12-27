using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>What happens once the plans of the scenario are used up: relations, rivals, alliances, wars and lost countries that return.</summary>
public class WorldOrderTests
{
    private const int Day = 24;
    private const int Month = 30 * Day;
    private const int Year = 365 * Day;
    private static readonly CountryId Yellow = Country('Y');

    [Fact]
    public void Countries_remember_an_attack_until_it_fades()
    {
        var game = Start("RRBB", [(Foot, 0), (Foot, 3)]);
        Assert.Empty(game.GetRelation(Blue, Red).Reasons);

        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(
            [new(RelationReasonKind.War, -100), new RelationReason(RelationReasonKind.Attacked, -60)], game.GetRelation(Blue, Red).Reasons);
        Assert.Equal(-100, game.GetRelation(Blue, Red).Points);
        Assert.Equal([RelationReasonKind.War], Kinds(game, Red, Blue));

        var start = game.CreateSnapshot();
        var later = Continue(start with { Wars = [], Time = new GameTime(10 * Year) });
        Assert.Equal([new RelationReason(RelationReasonKind.Attacked, -36)], later.GetRelation(Blue, Red).Reasons);
        Assert.Empty(Continue(start with { Wars = [], Time = new GameTime(25 * Year) }).GetRelation(Blue, Red).Reasons);

        GameSimulation Continue(GameSnapshot snapshot) => new(Create("RRBB", [(Foot, 0), (Foot, 3)]), snapshot);
    }

    [Fact]
    public void Help_binds_and_a_broken_treaty_divides()
    {
        var game = Start("RBGY", [], Alliance(Green, Blue), Alliance(Red, Yellow));

        game.Execute(new CancelTreaty(Red, Yellow, TreatyKind.Alliance));
        game.Execute(new DeclareWar(Red, Blue));

        Assert.Contains(new RelationReason(RelationReasonKind.Helped, 45), game.GetRelation(Blue, Green).Reasons);
        Assert.Contains(RelationReasonKind.CommonEnemy, Kinds(game, Green, Blue));
        Assert.Contains(new RelationReason(RelationReasonKind.BrokenTreaty, -30), game.GetRelation(Yellow, Red).Reasons);
        Assert.DoesNotContain(RelationReasonKind.BrokenTreaty, Kinds(game, Red, Yellow));
    }

    [Fact]
    public void Whoever_holds_the_homeland_of_others_is_disliked_by_them_and_by_everyone_else()
    {
        var game = Conquered("RRRBBBGG", lost: 2);

        Assert.Equal([RelationReasonKind.HoldsHomeland], Kinds(game, Blue, Red));
        Assert.Equal([RelationReasonKind.Conqueror], Kinds(game, Green, Red));
        Assert.Empty(game.GetRelation(Red, Blue).Reasons);
        Assert.Equal([Blue, Green], game.GetRelationsTo(Red).Select(relation => relation.Country));
    }

    [Fact]
    public void Great_powers_choose_the_strongest_other_one_as_rival_when_the_order_begins()
    {
        // Green is too weak for a great power, and Yellow too weak for the rival of Red.
        var data = Create("RBYG", [], By(20, 15, 7, 1)) with { Order = new WorldOrder(new GameTime(Year), 3) };
        var game = new GameSimulation(data, Green);
        Assert.Null(game.GetRival(Red));

        Run(game, Year);

        Assert.Equal((Blue, Red, Red, null), (game.GetRival(Red), game.GetRival(Blue), game.GetRival(Yellow), game.GetRival(Green)));
        Assert.Contains(RelationReasonKind.CommonRival, Kinds(game, Blue, Yellow));
    }

    [Fact]
    public void Countries_with_the_same_opponent_become_allies_for_some_years()
    {
        var game = new GameSimulation(Create("RRBYG", [], By(20, 0, 15, 15, 0)) with { Order = new WorldOrder(GameTime.Start, 3) }, Green);

        Run(game, 3 * Month);

        var alliance = Assert.Single(game.CreateSnapshot().Treaties);
        Assert.Equal((TreatyKind.Alliance, Blue, Yellow), (alliance.Kind, alliance.First, alliance.Second));
        Assert.InRange(alliance.Until!.Value.HoursSinceStart, 10 * Year, (10 * Year) + (3 * Month));
    }

    [Fact]
    public void Nobody_stays_the_ally_of_a_rival()
    {
        var game = new GameSimulation(
            Create("RBG", [], By(20, 15, 0), treaties: Alliance(Red, Blue)) with { Order = new WorldOrder(GameTime.Start, 2) }, Green);

        Run(game, 2 * Month);

        Assert.Contains(game.TakeEvents(), happened => happened is TreatyCancelled { Kind: TreatyKind.Alliance });
        Assert.DoesNotContain(game.CreateSnapshot().Treaties, treaty => treaty.Kind == TreatyKind.Alliance);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void Countries_attack_whom_they_hate_if_they_are_strong_enough(int divisions, bool attacks)
    {
        // Red holds blue homeland. Blue has no aggression at all, but wants it back.
        var game = Conquered("RRBBBG", lost: 2, [.. Enumerable.Repeat((Foot, 2), divisions), (Foot, 0)]);

        Run(game, 4 * Month);

        Assert.Equal(attacks, game.TakeEvents().Any(happened => happened
            is WarDeclared { Attacker.Value: "country.b", Defender.Value: "country.r", Reason: RelationReasonKind.HoldsHomeland }));
    }

    [Fact]
    public void After_a_war_countries_rest_for_some_years()
    {
        var start = Conquered("RRBBBG", lost: 2, (Foot, 2), (Foot, 2), (Foot, 2), (Foot, 0)).CreateSnapshot();
        var tired = new GameSimulation(
            Data("RRBBBG", (Foot, 2), (Foot, 2), (Foot, 2), (Foot, 0)),
            start with { Memories = [new Memory(Blue, Green, MemoryKind.Fought, GameTime.Start)] });

        Run(tired, 7 * Year);
        Assert.DoesNotContain(tired.TakeEvents(), happened => happened is WarDeclared);

        Run(tired, 2 * Year);
        Assert.Contains(tired.TakeEvents(), happened => happened is WarDeclared { Attacker.Value: "country.b" });
    }

    [Theory]
    [InlineData(15, false)]
    [InlineData(21, true)]
    public void Rivals_do_not_fight_each_other_again_for_twenty_years(int yearsSince, bool attacks)
    {
        var data = Create("RBG", [.. Enumerable.Repeat((Foot, 1), 8)], By(5, 5, 0)) with { Order = new WorldOrder(GameTime.Start, 2) };
        var game = new GameSimulation(data, new GameSimulation(data, Green).CreateSnapshot() with
        {
            Time = new GameTime(yearsSince * Year),
            Memories = [new Memory(Blue, Red, MemoryKind.Fought, GameTime.Start)],
        });

        Run(game, 4 * Month);

        Assert.Equal(attacks, game.TakeEvents().Any(happened => happened
            is WarDeclared { Attacker.Value: "country.b", Defender.Value: "country.r", Reason: RelationReasonKind.Rival }));
    }

    [Theory]
    [InlineData(15, false)]
    [InlineData(21, true)]
    public void Aggressive_countries_leave_an_old_victim_alone_for_twenty_years(int yearsSince, bool attacks)
    {
        // Nobody is hated here. Only the aggression of Blue leads to a war.
        var data = Create("RBG", [(Foot, 1), (Foot, 1), (Foot, 2), (Foot, 2), (Foot, 2)]) with { Order = new WorldOrder(GameTime.Start, 0) };
        data = data with { Countries = [.. data.Countries.Select(country => country with { Ai = new(country.Id == Blue ? 80 : 0, GameTime.Start) })] };
        var game = new GameSimulation(data, new GameSimulation(data, Green).CreateSnapshot() with
        {
            Time = new GameTime(yearsSince * Year),
            Memories = [new Memory(Blue, Red, MemoryKind.Fought, GameTime.Start)],
        });

        Run(game, 4 * Month);

        Assert.Equal(attacks, game.TakeEvents().Any(happened => happened is WarDeclared { Attacker.Value: "country.b", Defender.Value: "country.r" }));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Even_tired_countries_join_the_war_of_an_ally_unless_they_have_just_left_it(bool hasFoughtTarget, bool joins)
    {
        // Yellow, an ally of Blue, is at war with Red, which holds blue homeland.
        var data = Data("YRRBBBG", (Foot, 0), (Foot, 0), (Foot, 0), (Foot, 0), (Foot, 1), (Foot, 3), (Foot, 3));
        var start = new GameSimulation(data, Green).CreateSnapshot();
        var game = new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select((owner, i) => i is 4 or 5 ? new ProvinceOwner(owner.Province, Red) : owner)],
            Wars = [new War(Red, Yellow, GameTime.Start)],
            Treaties = [new Treaty(TreatyKind.Alliance, Blue, Yellow, null)],
            Memories = [new Memory(Blue, hasFoughtTarget ? Red : Green, MemoryKind.Fought, GameTime.Start)],
        });

        Run(game, (3 * Month) + (3 * Day));

        Assert.Equal(joins, game.TakeEvents().Any(happened => happened is WarDeclared { Attacker.Value: "country.b" }));
    }

    [Fact]
    public void Losers_buy_peace_with_what_they_have_lost()
    {
        // Red has occupied two of seven blue provinces for half a year, but not enough for a surrender.
        var data = Data("RRBBBBBBBG", (Foot, 0), (Foot, 8));
        var start = new GameSimulation(data, Green).CreateSnapshot();
        var game = new GameSimulation(data, start with
        {
            Time = new GameTime(Year),
            Owners = [.. start.Owners.Select((owner, i) => i is 7 or 8 ? owner with { Controller = Red } : owner)],
            Wars = [new War(Blue, Red, new GameTime(Year / 2))],
            Divisions = [],
        });

        Run(game, 2 * Month);

        Assert.Contains(game.TakeEvents(), happened => happened is PeaceMade { Terms: OfferKind.ConquestPeace });
        Assert.All([Province(7), Province(8)], province => Assert.Equal(Red, game.World.GetOwner(province)));
        Assert.Equal(Blue, game.World.GetOwner(Province(2)));
    }

    [Fact]
    public void Conquered_countries_return_with_an_army_money_and_peace()
    {
        var game = Restive("RRRRBBG", 990, withOrder: true, (Foot, 0));

        Run(game, 4 * Month);

        var restored = Assert.Single(game.TakeEvents().OfType<CountryRestored>());
        Assert.Equal((Blue, Red), (restored.Country, restored.From));
        Assert.All([Province(4), Province(5)], province => Assert.Equal(Blue, game.World.GetOwner(province)));
        Assert.Contains(game.Divisions, division => division.Owner == Blue && division.Location == Province(4));
        Assert.Contains(game.CreateSnapshot().Treaties, treaty => (treaty.Kind, treaty.First, treaty.Second) == (TreatyKind.NonAggression, Blue, Red));
        Assert.Contains(RelationReasonKind.Conquered, Kinds(game, Blue, Red));
        Assert.Empty(game.Unrest);
    }

    [Fact]
    public void Garrisons_calm_a_conquered_country()
    {
        var game = Restive("RRRRBBG", 500, withOrder: true, (Foot, 4));
        var before = Assert.Single(game.Unrest);
        Assert.Equal((Blue, Red, 50, 1, 1), (before.Country, before.Occupier, before.Percent, before.Garrison, before.NeededGarrison));

        game.Execute(new StopDivision(Red, new(1)));
        Run(game, 2 * Year);

        Assert.True(Assert.Single(game.CreateSnapshot().Unrest).Points < 500);
    }

    [Fact]
    public void Without_an_order_conquered_countries_never_return()
    {
        var game = Restive("RRRRBBG", 990, withOrder: false, (Foot, 0));

        Run(game, 4 * Month);

        Assert.DoesNotContain(game.TakeEvents(), happened => happened is CountryRestored);
        Assert.Equal(990, Assert.Single(game.CreateSnapshot().Unrest).Points);
    }

    [Fact]
    public void Loaded_games_continue_exactly_like_the_running_one()
    {
        var data = Create(
                "RRRBBBYYYGGG",
                [(Foot, 0), (Foot, 1), (Foot, 3), (Foot, 4), (Foot, 6), (Foot, 7), (Tank, 9), (Foot, 10)],
                i => i % 3 == 0 ? 12 - i : 1,
                new AiProfile(40, new GameTime(Year)))
            with
        { Order = new WorldOrder(new GameTime(Year), 3) };
        var running = new GameSimulation(data, Green);
        Run(running, (2 * Year) + 77);
        var loaded = new GameSimulation(data, running.CreateSnapshot());

        Run(running, 8 * Year);
        Run(loaded, 8 * Year);

        Assert.NotEmpty(running.CreateSnapshot().Memories);
        Assert.Equivalent(running.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    [Fact]
    public void Contradictory_memories_and_unrest_are_rejected()
    {
        var data = Data("RB");
        var start = new GameSimulation(data, Red).CreateSnapshot();

        Assert.Throws<ArgumentException>(() => new GameSimulation(data, start with { Memories = [new(Red, Red, MemoryKind.Fought, GameTime.Start)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(data, start with { Memories = [new(Red, Blue, MemoryKind.Fought, new(5))] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(data, start with { Unrest = [new(Blue, Unrest.Full + 1)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(data, start with { Unrest = [new(Green, 1)] }));
    }

    /// <summary>Factories per province.</summary>
    private static Func<int, int> By(params int[] industry) => province => industry[province];

    private static RelationReasonKind[] Kinds(GameSimulation game, CountryId country, CountryId other) =>
        [.. game.GetRelation(country, other).Reasons.Select(reason => reason.Kind)];

    private static TreatyDefinition Alliance(CountryId first, CountryId second) =>
        new(TreatyKind.Alliance, first, second, GameTime.Start, null);

    /// <summary>A world with an order from the start, but without great powers.</summary>
    private static WorldData Data(string map, params (UnitTypeId Type, int Province)[] divisions) =>
        Create(map, divisions) with { Order = new WorldOrder(GameTime.Start, 0) };

    private static GameSimulation Start(string map, (UnitTypeId Type, int Province)[] divisions, params TreatyDefinition[] treaties) =>
        new(Create(map, divisions, treaties: treaties), Red);

    /// <summary>Red owns the last blue provinces. The player watches from Green.</summary>
    private static GameSimulation Conquered(string map, int lost, params (UnitTypeId Type, int Province)[] divisions)
    {
        var data = Data(map, divisions);
        var start = new GameSimulation(data, Green).CreateSnapshot();
        var end = map.LastIndexOf('B');
        return new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select((owner, i) => i > end - lost && i <= end ? new ProvinceOwner(owner.Province, Red) : owner)],
        });
    }

    /// <summary>Red owns all of Blue, which has some unrest already.</summary>
    private static GameSimulation Restive(string map, int unrest, bool withOrder, params (UnitTypeId Type, int Province)[] divisions)
    {
        var data = Data(map, divisions);
        data = withOrder ? data : data with { Order = null };
        var start = new GameSimulation(data, Green).CreateSnapshot();
        return new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select(owner => owner.Country == Blue ? new ProvinceOwner(owner.Province, Red) : owner)],
            Divisions = [.. start.Divisions.Select(division => division with { Owner = Red })],
            Unrest = [new Unrest(Blue, unrest)],
        });
    }

    private static void Run(GameSimulation game, int hours) =>
        Assert.Equal(hours, game.Advance(hours, TestContext.Current.CancellationToken));
}

using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>What allies ask each other for: arms, common landings, buildings and troops.</summary>
public class WishTests
{
    private const int Day = 24;
    private const int Year = 365 * Day;

    [Fact]
    public void Only_allies_can_be_asked()
    {
        var game = new GameSimulation(Create("RRBBGG", [], _ => 10), Red);
        CommandResult Ask(CountryId target, int percent = 10) => game.CheckWish(new MakeWish(Red, target, WishKind.Arms, Percent: percent));

        Assert.Equal(CommandResult.NotAllied, Ask(Blue));
        Ally(game, Red, Blue);
        Assert.Equal(CommandResult.Accepted, Ask(Blue));
        Assert.Equal(CommandResult.NotAllied, Ask(Green));
        Assert.Equal(CommandResult.InvalidCountry, Ask(Red));
        Assert.Equal(CommandResult.InvalidCountry, Ask(new("country.none")));
        Assert.Equal(CommandResult.InvalidValue, Ask(Blue, 0));
        Assert.Equal(CommandResult.InvalidValue, Ask(Blue, ForeignSupport.MostPercent + 1));
        Assert.Throws<ArgumentException>(() => game.CheckWish(new DeclareWar(Red, Blue)));
    }

    [Fact]
    public void An_ally_makes_arms_for_a_year_and_is_remembered_for_it()
    {
        var game = Allied();
        Assert.Equal(CommandResult.Accepted, game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10)));
        Assert.Equal(CommandResult.AskedRecently, game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10)));

        Run(game, 2 * Day);

        var support = Assert.Single(game.Supports).Support;
        Assert.Equal((Blue, Red, 0, 10, 0), (support.Supporter, support.Recipient, support.MoneyPercent, support.ArmsPercent, support.Tension));
        Assert.Equal(WishState.Granted, Assert.Single(game.WishesOfPlayer).State);
        Assert.Contains(game.CreateSnapshot().Memories, memory => (memory.Holder, memory.About, memory.Kind) == (Red, Blue, MemoryKind.Favoured));

        Run(game, Year);

        Assert.Empty(game.WishesOfPlayer);
        Assert.DoesNotContain(game.Supports, info => info.Support.IsActive);
        Assert.Equal(WishEnd.Fulfilled, Assert.Single(game.TakeEvents().OfType<WishEnded>()).End);
    }

    [Fact]
    public void Arms_for_an_ally_in_the_same_war_strain_nothing()
    {
        var game = new GameSimulation(Create("RRGGBB", [(Foot, 0)], i => i < 2 ? 10 : 0), Red);
        Ally(game, Red, Blue);
        game.Execute(new DeclareWar(Green, Red));
        Assert.True(game.IsAtWar(Blue, Green));

        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSupport(Red, Blue, 10, 10)));
        Run(game, 40 * Day);

        var info = Assert.Single(game.Supports, info => info.Support.Supporter == Red);
        Assert.Equal((0, 0), (info.Support.Tension, info.TensionPerMonth));
        Assert.True(info.Support.Money > 0);
        Assert.Equal(
            CommandResult.AlreadyAtWar, game.CheckSupport(new SendVolunteers(Red, game.Divisions.First(division => division.Owner == Red).Id, Blue)));
    }

    [Fact]
    public void Whoever_stops_promised_arms_early_is_remembered_for_that()
    {
        var game = Allied(player: Blue);
        Assert.Equal(CommandResult.Accepted, game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerWish(Blue, Red, WishKind.Arms, true)));
        Run(game, 3 * Day);
        game.TakeEvents();

        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSupport(Blue, Red, 0, 5)));
        Run(game, 2 * Day);

        var end = Assert.Single(game.TakeEvents().OfType<WishEnded>());
        Assert.Equal((WishEnd.Broken, Blue), (end.End, end.By));
        Assert.Contains(game.CreateSnapshot().Memories, memory => (memory.Holder, memory.About, memory.Kind) == (Red, Blue, MemoryKind.Offended));
        Assert.Equal(5, Assert.Single(game.Supports).Support.ArmsPercent);
    }

    [Fact]
    public void A_country_with_few_factories_keeps_its_arms()
    {
        var game = new GameSimulation(Create("RRBB", [], i => i < 2 ? 20 : 2), Red);
        Ally(game, Red, Blue);
        game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10));

        Run(game, 2 * Day);

        Assert.Equal(WishRefusal.OwnNeed, Assert.Single(game.TakeEvents().OfType<WishAnswered>()).Reason);
        Assert.Equal(CommandResult.AskedRecently, game.CheckWish(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10)));
        Run(game, 61 * Day);
        Assert.Equal(CommandResult.Accepted, game.CheckWish(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10)));
    }

    [Fact]
    public void Nobody_sends_more_arms_than_a_tiny_country_can_use()
    {
        var game = new GameSimulation(Create("RBBBBBBBBB", [], i => i == 0 ? 1 : 20), Red);
        Ally(game, Red, Blue);
        game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: ForeignSupport.MostPercent));

        Run(game, 2 * Day);

        Assert.Equal(WishRefusal.NoUse, Assert.Single(game.TakeEvents().OfType<WishAnswered>()).Reason);
    }

    [Fact]
    public void The_player_has_two_weeks_to_answer()
    {
        var game = Allied(player: Blue);
        game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10));
        Assert.Equal(CommandResult.NoSuchWish, game.Execute(new AnswerWish(Blue, Red, WishKind.Wing, true)));

        Run(game, 16 * Day);

        Assert.Equal(WishEnd.Lapsed, Assert.Single(game.TakeEvents().OfType<WishEnded>()).End);
        Assert.Equal(WishState.Declined, Assert.Single(game.WishesOfPlayer).State);
        Assert.Equal(CommandResult.NoSuchWish, game.Execute(new AnswerWish(Blue, Red, WishKind.Arms, true)));
        Assert.Empty(game.Supports);
    }

    [Fact]
    public void An_ally_builds_what_it_is_asked_for_first()
    {
        var game = Allied(player: Red);
        Ask(WishKind.Factory, 3);
        Ask(WishKind.Division, null);

        Run(game, Day + 1);

        var blue = game.CreateSnapshot().Economies.Single(economy => economy.Country == Blue);
        Assert.Equal((Province(3), false), (blue.Construction[0].Province, blue.Construction[0].IsFortification));
        Assert.Equal(Tank, blue.Queue[0].Type);
        Assert.Equal(CommandResult.NotYourProvince, game.CheckWish(new MakeWish(Red, Blue, WishKind.Fortification, Province(0))));
        Assert.Equal(CommandResult.UnknownProvince, game.CheckWish(new MakeWish(Red, Blue, WishKind.Fortification)));
        Assert.Equal(CommandResult.NotResearched, game.CheckWish(new MakeWish(Red, Blue, WishKind.Wing)));
        Run(game, 181 * Day);
        Assert.Empty(game.WishesOfPlayer);

        void Ask(WishKind kind, int? province) => Assert.Equal(
            CommandResult.Accepted, game.Execute(new MakeWish(Red, Blue, kind, province is { } place ? Province(place) : null)));
    }

    [Fact]
    public void Allies_land_together_on_the_agreed_day()
    {
        var game = Overseas(3, 12);
        var wish = new MakeWish(Red, Blue, WishKind.Landing, Province(4));
        Assert.Equal(CommandResult.Accepted, game.Execute(wish));
        Run(game, Day + 1);

        var landing = Assert.Single(game.WishesOfPlayer);
        Assert.Equal(WishState.Granted, landing.State);
        Assert.Equal(CommandResult.AskedRecently, game.CheckWish(new MakeWish(Blue, Red, WishKind.Landing, Province(4))));
        Assert.DoesNotContain(game.Divisions, division => division.Owner == Blue && division.Path.Count > 0);

        // The ally waits for the day, and the player sends the own troops in time.
        Run(game, 24 * Day);
        Assert.Contains(game.TakeEvents(), happened => happened is LandingNear);
        foreach (var division in game.Divisions.Where(division => division.Owner == Red).ToArray())
        {
            Assert.Equal(CommandResult.Accepted, game.Execute(new MoveDivision(Red, division.Id, Province(4))));
        }

        Run(game, 20 * Day);

        var end = Assert.Single(game.TakeEvents().OfType<WishEnded>());
        Assert.True(end.Wish is { HasFromCome: true, HasToCome: true });
        Assert.Equal(WishEnd.Fulfilled, end.End);
        Assert.NotEqual(Green, game.World.GetController(Province(4)));
    }

    [Fact]
    public void Whoever_stays_at_home_lets_the_partner_down()
    {
        var game = Overseas(3, 12, defenders: 8);
        game.Execute(new MakeWish(Red, Blue, WishKind.Landing, Province(4)));
        game.Execute(new AnswerWish(Blue, Red, WishKind.Landing, true));

        Run(game, 46 * Day);

        var end = Assert.Single(game.TakeEvents().OfType<WishEnded>());
        Assert.Equal((WishEnd.Broken, Red), (end.End, end.By));
        Assert.Contains(game.CreateSnapshot().Memories, memory => (memory.Holder, memory.About, memory.Kind) == (Blue, Red, MemoryKind.Offended));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(25, true)]
    public void A_landing_can_be_called_off_in_time(int days, bool isLate)
    {
        var game = Overseas(3, 12);
        game.Execute(new MakeWish(Red, Blue, WishKind.Landing, Province(4)));
        game.Execute(new AnswerWish(Blue, Red, WishKind.Landing, true));
        Assert.Equal(CommandResult.NoSuchWish, game.Execute(new CallOffLanding(Red, Green)));
        Run(game, days * Day);

        Assert.Equal(CommandResult.Accepted, game.Execute(new CallOffLanding(Red, Blue)));

        Assert.Empty(game.WishesOfPlayer);
        Assert.Equal(isLate, game.CreateSnapshot().Memories.Any(memory => (memory.Holder, memory.Kind) == (Blue, MemoryKind.Offended)));
    }

    [Fact]
    public void Nobody_lands_without_ships_against_far_too_many_or_without_a_war()
    {
        Assert.Equal(WishRefusal.NoTroops, Answer(Overseas(3, 1)));
        Assert.Equal(WishRefusal.TooDangerous, Answer(Overseas(1, 4, defenders: 40)));

        var game = Overseas(3, 12);
        Assert.Equal(CommandResult.NotAtWar, game.CheckWish(new MakeWish(Red, Blue, WishKind.Landing, Province(0))));
        Assert.Equal(CommandResult.NoAccess, game.CheckWish(new MakeWish(Red, Blue, WishKind.Landing, Province(5))));

        static WishRefusal? Answer(GameSimulation game)
        {
            Assert.Equal(CommandResult.Accepted, game.Execute(new MakeWish(Red, Blue, WishKind.Landing, Province(4))));
            Run(game, Day + 1);
            return Assert.Single(game.TakeEvents().OfType<WishAnswered>()).Reason;
        }
    }

    [Fact]
    public void A_computer_asks_for_arms_against_a_superior_enemy()
    {
        var game = new GameSimulation(
            Create("RRBBGG", [(Foot, 2), .. Enumerable.Repeat((Foot, 4), 4)], i => i < 2 ? 20 : 5), Red);
        Ally(game, Red, Blue);
        game.Execute(new DeclareWar(Green, Blue));

        for (var day = 0; day < 31 && !game.WishesOfPlayer.Any(); day++)
        {
            Run(game, Day);
        }

        var wish = Assert.Single(game.WishesOfPlayer);
        Assert.Equal((Blue, Red, WishKind.Arms, WishState.Pending), (wish.From, wish.To, wish.Kind, wish.State));
        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerWish(Red, Blue, WishKind.Arms, true)));
        Assert.Equal(AllyWish.UsualPercent, Assert.Single(game.Supports).Support.ArmsPercent);
    }

    [Fact]
    public void Wishes_end_with_the_alliance()
    {
        var game = Allied();
        game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10));
        Run(game, 2 * Day);
        game.Execute(new CancelTreaty(Red, Blue, TreatyKind.Alliance));
        Run(game, Day);

        Assert.Empty(game.WishesOfPlayer);
        Assert.Equal(WishEnd.Pointless, Assert.Single(game.TakeEvents().OfType<WishEnded>()).End);
        Assert.DoesNotContain(game.Supports, info => info.Support.IsActive);
    }

    [Fact]
    public void A_loaded_game_goes_on_with_the_same_agreements()
    {
        var world = OverseasWorld(3, 12, 1);
        var game = Begin(world);
        game.Execute(new MakeWish(Red, Blue, WishKind.Landing, Province(4)));
        game.Execute(new MakeWish(Red, Blue, WishKind.Arms, Percent: 10));
        Run(game, 10 * Day);

        var loaded = new GameSimulation(world, game.CreateSnapshot());
        Run(game, 30 * Day);
        Run(loaded, 30 * Day);

        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    [Fact]
    public void A_contradictory_wish_is_rejected()
    {
        var world = Create("RRBB", []);
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        AllyWish[] wrong =
        [
            new(Red, Red, WishKind.Arms, WishState.Pending, new(100), Percent: 10),
            new(Red, Blue, WishKind.Arms, WishState.Pending, new(100)),
            new(Red, Blue, WishKind.Landing, WishState.Pending, new(100)),
            new(Red, Blue, WishKind.Landing, WishState.Granted, new(100), Province(2)),
            new(Red, new("country.none"), WishKind.Wing, WishState.Pending, new(100)),
        ];
        Assert.All(wrong, wish => Assert.ThrowsAny<ArgumentException>(() => new GameSimulation(world, snapshot with { Wishes = [wish] })));
    }

    /// <summary>Red and Blue are allied. Blue has as many factories as Red.</summary>
    private static GameSimulation Allied(CountryId? player = null)
    {
        var game = new GameSimulation(Create("RRBB", [], _ => 10), player ?? Red);
        Ally(game, Red, Blue);
        return game;
    }

    /// <summary>Red and Blue fight together against Green, which lives beyond a neutral country and the sea. Red is led by the player.</summary>
    private static GameSimulation Overseas(int own, int allied, int defenders = 1) => Begin(OverseasWorld(own, allied, defenders));

    private static WorldData OverseasWorld(int own, int allied, int defenders) =>
        Create(
            "RRBYGGG",
            [.. Enumerable.Repeat((Foot, 0), own), .. Enumerable.Repeat((Foot, 2), allied), .. Enumerable.Repeat((Foot, 4), defenders)],
            i => i is 0 or 2 ? 20 : 0).WithSeas([[0, 2], [4]]);

    private static GameSimulation Begin(WorldData world)
    {
        var game = new GameSimulation(world, Red);
        Ally(game, Red, Blue);
        game.Execute(new DeclareWar(Red, Green));
        if (!game.IsAtWar(Blue, Green))
        {
            game.Execute(new DeclareWar(Blue, Green));
        }

        game.TakeEvents();
        return game;
    }

    private static void Ally(GameSimulation game, CountryId first, CountryId second)
    {
        game.Execute(new MakeOffer(first, second, OfferKind.Alliance));
        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerOffer(second, first, OfferKind.Alliance, true)));
        game.TakeEvents();
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

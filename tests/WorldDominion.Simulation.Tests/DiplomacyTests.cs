using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public class DiplomacyTests
{
    private const int Day = 24;
    private static readonly CountryId Yellow = Country('Y');

    [Fact]
    public void Allies_and_guarantors_join_the_war_of_a_victim_and_become_allies()
    {
        var game = Start("RBGY", Red, [], Treaty(TreatyKind.Alliance, Green, Blue), Treaty(TreatyKind.Guarantee, Yellow, Blue));

        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareWar(Red, Blue)));

        Assert.True(game.IsAtWar(Red, Blue) && game.IsAtWar(Red, Green) && game.IsAtWar(Red, Yellow));
        Assert.Equal([Green, Yellow], game.TakeEvents().OfType<WarJoined>().Select(joined => joined.Country));
        Assert.Equal(
            [new Treaty(TreatyKind.Alliance, Blue, Green, null), new Treaty(TreatyKind.Alliance, Blue, Yellow, null)],
            game.CreateSnapshot().Treaties);
    }

    [Fact]
    public void Allies_of_the_attacker_and_countries_bound_to_both_stay_out()
    {
        var game = Start(
            "RBGY", Red, [],
            Treaty(TreatyKind.Alliance, Red, Yellow), Treaty(TreatyKind.Alliance, Green, Blue), Treaty(TreatyKind.NonAggression, Green, Red));

        game.Execute(new DeclareWar(Red, Blue));

        Assert.Equal([new War(Blue, Red, GameTime.Start)], game.CreateSnapshot().Wars);
    }

    [Theory]
    [InlineData(TreatyKind.Alliance)]
    [InlineData(TreatyKind.NonAggression)]
    [InlineData(TreatyKind.Guarantee)]
    public void Treaties_forbid_an_attack(TreatyKind kind)
    {
        var game = Start("RB", Red, [], Treaty(kind, Red, Blue));

        Assert.Equal(CommandResult.TreatyInForce, game.Execute(new DeclareWar(Red, Blue)));
        Assert.DoesNotContain(new DeclareWar(Red, Blue), game.GetDiplomaticOptions(Blue));
    }

    [Fact]
    public void Troops_march_through_allies_and_liberate_their_provinces()
    {
        // Blue holds the last green province. Red comes through Green and gives it back.
        var data = Create("RGGB", [(Tank, 0), (Tank, 0)], treaties: Treaty(TreatyKind.Alliance, Red, Green));
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select(owner => owner.Province == Province(2) ? owner with { Controller = Blue } : owner)],
            Wars = [new(Blue, Green, GameTime.Start), new(Blue, Red, GameTime.Start)],
        });

        Assert.Equal(CommandResult.Accepted, game.Execute(new MoveDivision(Red, new(1), Province(2))));
        Run(game, 2 * Day);

        Assert.Equal(Green, game.World.GetController(Province(2)));
        Assert.Equal(Province(2), game.Divisions.First().Location);
        Assert.True(game.Divisions.First().SupplyPercent > 0);
    }

    [Fact]
    public void Ending_an_alliance_sends_troops_home_and_leaves_time_before_a_war()
    {
        var game = Start("RRG", Red, [(Tank, 1)], Treaty(TreatyKind.Alliance, Red, Green));
        game.Execute(new MoveDivision(Red, new(1), Province(2)));
        Run(game, 2 * Day);
        Assert.Equal(Province(2), game.Divisions.Single().Location);

        Assert.Equal(CommandResult.Accepted, game.Execute(new CancelTreaty(Red, Green, TreatyKind.Alliance)));

        Assert.Equal(Province(1), game.Divisions.Single().Location);
        Assert.Equal(CommandResult.TreatyInForce, game.Execute(new DeclareWar(Red, Green)));
        Assert.Equal(CommandResult.NoSuchTreaty, game.Execute(new CancelTreaty(Red, Green, TreatyKind.NonAggression)));
        Run(game, 91 * Day);
        Assert.Contains(game.TakeEvents(), happened => happened is TreatyExpired);
        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareWar(Red, Green)));
    }

    [Fact]
    public void Allies_cannot_be_left_alone_in_a_war()
    {
        var game = Start("RBG", Red, [], Treaty(TreatyKind.Alliance, Blue, Green));
        game.Execute(new DeclareWar(Red, Blue));

        Assert.Equal(CommandResult.PartnerAtWar, game.Execute(new CancelTreaty(Green, Blue, TreatyKind.Alliance)));
    }

    [Theory]
    [InlineData(OfferKind.StatusQuoPeace, "country.b", "country.b")]
    [InlineData(OfferKind.ConquestPeace, "country.b", "country.r")]
    public void Peace_returns_or_transfers_provinces_but_never_a_capital(OfferKind terms, string first, string second)
    {
        // Red holds the blue provinces 1, the capital, and 2.
        var data = Create("RBBBBB", []);
        var start = new GameSimulation(data, Blue).CreateSnapshot();
        var game = new GameSimulation(data, start with
        {
            Owners = [.. start.Owners.Select(owner =>
                owner.Province == Province(1) || owner.Province == Province(2) ? owner with { Controller = Red } : owner)],
            Wars = [new(Blue, Red, GameTime.Start)],
        });

        Assert.Equal(CommandResult.Accepted, game.Execute(new MakeOffer(Red, Blue, terms)));
        Assert.Equal(CommandResult.AlreadyOffered, game.Execute(new MakeOffer(Red, Blue, terms)));
        Assert.Equal(terms, Assert.Single(game.OffersToPlayer).Kind);
        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerOffer(Blue, Red, terms, true)));

        Assert.False(game.IsAtWar(Red, Blue));
        Assert.Equal((new CountryId(first), new CountryId(first)), Holder(game, 1));
        Assert.Equal((new CountryId(second), new CountryId(second)), Holder(game, 2));
        Assert.Empty(game.OffersToPlayer);
        Assert.Equal(CommandResult.TreatyInForce, game.Execute(new DeclareWar(Red, Blue)));
        Assert.Contains(game.TakeEvents(), happened => happened is PeaceMade);
    }

    [Fact]
    public void Proposals_can_be_declined_and_lapse()
    {
        var game = Start("RB", Red, []);
        game.Execute(new MakeOffer(Blue, Red, OfferKind.Alliance));
        game.Execute(new MakeOffer(Blue, Red, OfferKind.NonAggression));

        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerOffer(Red, Blue, OfferKind.Alliance, false)));
        Assert.Equal(CommandResult.NoSuchOffer, game.Execute(new AnswerOffer(Red, Blue, OfferKind.Alliance, true)));
        Assert.Equal(CommandResult.NotAtWar, game.Execute(new MakeOffer(Blue, Red, OfferKind.StatusQuoPeace)));
        Assert.Contains(game.TakeEvents(), happened => happened is OfferDeclined);
        Run(game, 15 * Day);

        Assert.Empty(game.OffersToPlayer);
        Assert.Empty(game.CreateSnapshot().Treaties);
    }

    [Fact]
    public void Offered_options_are_exactly_the_ones_that_are_accepted()
    {
        var game = Start("RB", Red, [], Treaty(TreatyKind.Guarantee, Red, Blue));

        Assert.Equal(
            [
                new MakeOffer(Red, Blue, OfferKind.Alliance),
                new MakeOffer(Red, Blue, OfferKind.NonAggression),
                new CancelTreaty(Red, Blue, TreatyKind.Guarantee),
            ],
            game.GetDiplomaticOptions(Blue));
        Assert.Empty(game.GetDiplomaticOptions(Red));
    }

    [Fact]
    public void The_computer_signs_the_treaties_of_the_scenario_and_ends_them_in_time()
    {
        var game = Start(
            "RBG", Red, [],
            new TreatyDefinition(TreatyKind.Alliance, Blue, Green, new(10 * Day), new(20 * Day)),
            new TreatyDefinition(TreatyKind.NonAggression, Red, Blue, new(10 * Day), null));

        Run(game, 13 * Day);
        Assert.Equal([new Treaty(TreatyKind.Alliance, Blue, Green, new(20 * Day))], game.CreateSnapshot().Treaties);

        // The player has to decide, even as the first partner of the treaty.
        Assert.Equal((OfferKind.NonAggression, Blue), (game.OffersToPlayer.Single().Kind, game.OffersToPlayer.Single().From));

        Run(game, 10 * Day);
        Assert.Empty(game.CreateSnapshot().Treaties);
    }

    [Fact]
    public void The_computer_accepts_an_alliance_only_against_a_common_threat()
    {
        AiProfile Threat(CountryId id) => new(id == Green ? 80 : 0, GameTime.End);
        var data = Create("YRGB", []);
        data = data with { Countries = [.. data.Countries.Select(country => country with { Ai = Threat(country.Id) })] };
        var game = new GameSimulation(data, Red);

        game.Execute(new MakeOffer(Red, Blue, OfferKind.Alliance));
        game.Execute(new MakeOffer(Red, Yellow, OfferKind.Alliance));
        Run(game, 2 * Day);

        Assert.Equal([new Treaty(TreatyKind.Alliance, Blue, Red, null)], game.CreateSnapshot().Treaties);
    }

    [Fact]
    public void Helpers_of_a_victim_deter_the_computer_unless_it_has_a_goal()
    {
        (UnitTypeId, int)[] divisions = [(Foot, 0), (Foot, 0), (Foot, 0), (Foot, 0), (Foot, 1), .. Enumerable.Repeat((Foot, 2), 8)];
        var data = Create("BGRY", divisions, treaties: Treaty(TreatyKind.Alliance, Green, Red));
        data = data with
        {
            Countries = [.. data.Countries.Select(country => country with { Ai = new(country.Id == Blue ? 80 : 0, GameTime.Start) })],
        };
        var peaceful = new GameSimulation(data, Yellow);
        var ambitious = new GameSimulation(data with { Goals = [new(Blue, Green, new(100 * Day))] }, Yellow);

        Run(peaceful, 365 * Day);
        Run(ambitious, 99 * Day);
        Assert.Empty(peaceful.TakeEvents().OfType<WarDeclared>());
        Assert.Empty(ambitious.TakeEvents().OfType<WarDeclared>());

        Run(ambitious, 5 * Day);
        Assert.Equal((Blue, Green), ambitious.TakeEvents().OfType<WarDeclared>().Select(war => (war.Attacker, war.Defender)).Single());
        Assert.True(ambitious.IsAtWar(Red, Blue));
    }

    [Fact]
    public void Countries_that_cannot_reach_each_other_make_peace()
    {
        // Yellow separates the two enemies and stays neutral.
        var game = Start("RYB", Yellow, [(Foot, 0), (Foot, 2)]);
        game.Execute(new DeclareWar(Red, Blue));

        Run(game, 250 * Day);

        Assert.Contains(game.TakeEvents(), happened => happened is PeaceMade);
        Assert.False(game.IsAtWar(Red, Blue));
    }

    [Fact]
    public void Army_groups_fight_from_the_provinces_of_an_ally()
    {
        var game = Start("RGB", Red, [(Tank, 0), (Tank, 0), (Tank, 0), (Foot, 2)], Treaty(TreatyKind.Alliance, Red, Green));
        game.Execute(new DeclareWar(Red, Blue));
        game.Execute(new CreateArmyGroup(Red, [new(1), new(2), new(3)]));
        game.Execute(new SetArmyGroupOrder(Red, new(1), ArmyGroupOrder.Attack, Blue));

        Run(game, 60 * Day);

        Assert.Contains(game.TakeEvents(), happened => happened is CountrySurrendered { Country.Value: "country.b" });
    }

    private static TreatyDefinition Treaty(TreatyKind kind, CountryId first, CountryId second) =>
        new(kind, first, second, GameTime.Start, null);

    private static GameSimulation Start(
        string map, CountryId player, (UnitTypeId Type, int Province)[] divisions, params TreatyDefinition[] treaties) =>
        new(Create(map, divisions, treaties: treaties), player);

    private static (CountryId Owner, CountryId Controller) Holder(GameSimulation game, int province) =>
        (game.World.GetOwner(Province(province)), game.World.GetController(Province(province)));

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

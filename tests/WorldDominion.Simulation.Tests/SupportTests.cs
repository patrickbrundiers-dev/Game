using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Countries that help one side in the wars of others, or a movement, without fighting themselves.</summary>
public class SupportTests
{
    private const int Day = 24;
    private const int Month = 30 * Day;
    private const int Year = 365 * Day;
    private static readonly GoodId Ore = new("good.ore");
    private static readonly GoodId Arms = new("good.arms");
    private static readonly CountryId Native = Country('N');
    private static readonly CountryId Yellow = Country('Y');

    [Fact]
    public void Money_goes_from_the_supporter_to_a_country_at_war()
    {
        var game = AtWar();
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSupport(Green, Blue, 10, 0)));

        Run(game, 2 * Day);

        var (from, to) = (game.GetCountry(Green).Economy.Budget, game.GetCountry(Blue).Economy.Budget);
        Assert.True(from.Taxes > 0);
        Assert.Equal(-from.Taxes / 10, from.Support);
        Assert.Equal(-from.Support, to.Support);
        var info = Assert.Single(game.Supports);
        Assert.Equal((Green, Blue, 10, 0), (info.Support.Supporter, info.Support.Recipient, info.Support.MoneyPercent, info.Support.ArmsPercent));
        Assert.Equal([Red], info.Against);
        Assert.InRange(info.Support.Money, to.Support, to.Support * 2);
    }

    [Fact]
    public void Arms_are_made_by_the_supporter_and_used_by_the_recipient()
    {
        // Red cannot reach Blue. Blue has no ore and no factories, so it cannot make any arms itself.
        var world = Create("RRGGBB", [(Tank, 4)], i => i is 2 or 3 ? 20 : 0);
        world = world with
        {
            Goods = [new(Ore, "Erz", 2, 0, []), new(Arms, "Waffen", 0, 500, [new(Ore, 1)])],
            UnitTypes = [.. world.UnitTypes.Select(type => type.Id == Tank ? type with { Equipment = [new(Arms, 50)] } : type)],
            Provinces = [.. world.Provinces.Select((province, i) => i == 2 ? province with { Deposits = [new(Ore, 100)] } : province)],
        };
        var game = new GameSimulation(world, Green);
        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(0, Stock(game, Blue));

        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSupport(Green, Blue, 0, 20)));
        Run(game, 5 * Day);

        var sent = Assert.Single(game.Supports).Support.Arms;
        Assert.True(sent > 0);
        Assert.InRange(Stock(game, Blue), 1, long.MaxValue);

        // Nobody gets more than it can use.
        Run(game, 100 * Day);
        Assert.InRange(Stock(game, Blue), 1, 20_000);
        var later = Assert.Single(game.Supports).Support.Arms;
        Run(game, 10 * Day);
        Assert.Equal(later, Assert.Single(game.Supports).Support.Arms);

        static long Stock(GameSimulation game, CountryId country) =>
            game.GetCountry(country).Economy.Goods.Single(good => good.Definition.Id == Arms).Stock;
    }

    [Fact]
    public void Only_a_war_of_others_can_be_supported()
    {
        var game = new GameSimulation(World("RRBBGGYY", new TreatyDefinition(TreatyKind.Alliance, Red, Yellow, GameTime.Start, null)), Green);
        CommandResult Try(CountryId issuer, CountryId recipient, int money = 5, int arms = 5) =>
            game.CheckSupport(new SetSupport(issuer, recipient, money, arms));

        Assert.Equal(CommandResult.NotAtWar, Try(Green, Blue));
        SignAlliance(game, Red, Yellow);
        game.Execute(new DeclareWar(Red, Blue));

        Assert.Equal(CommandResult.Accepted, Try(Green, Blue));
        Assert.Equal(CommandResult.Accepted, Try(Green, Red));
        Assert.Equal(CommandResult.InvalidCountry, Try(Green, Green));
        Assert.Equal(CommandResult.InvalidCountry, Try(Green, new("country.none")));
        Assert.Equal(CommandResult.AlreadyAtWar, Try(Red, Blue));
        Assert.Equal(CommandResult.TreatyInForce, Try(Yellow, Blue));
        Assert.Equal(CommandResult.InvalidValue, Try(Green, Blue, ForeignSupport.MostPercent + 1));
        Assert.Equal(CommandResult.InvalidValue, Try(Green, Blue, 0, -1));
        Assert.Equal(CommandResult.NoSuchSupport, Try(Green, Blue, 0, 0));
        Assert.Throws<ArgumentException>(() => game.CheckSupport(new DeclareWar(Green, Blue)));
    }

    [Fact]
    public void All_support_together_has_a_limit()
    {
        var game = AtWar();
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSupport(Green, Blue, 20, 0)));

        // Even both sides of a war can be supported, but not with everything.
        Assert.Equal(CommandResult.TooMuchSupport, game.Execute(new SetSupport(Green, Red, 11, 0)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSupport(Green, Red, 10, 20)));
        Assert.Equal(CommandResult.TooMuchSupport, game.Execute(new SetSupport(Green, Blue, 20, 11)));
    }

    [Fact]
    public void Volunteers_fight_for_the_recipient_and_come_home_after_the_war()
    {
        var game = AtWar((Foot, 4), 16);
        var chosen = game.Divisions.First(division => division.Owner == Green).Id;

        Assert.Equal(2, game.GetFreeVolunteers(Green));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SendVolunteers(Green, chosen, Blue)));

        var volunteer = game.Divisions.Single(division => division.Id == chosen);
        Assert.Equal((Blue, Green, Province(2), 0), (volunteer.Owner, volunteer.Origin, volunteer.Location, volunteer.Organisation));
        Assert.Equal((1, 25), (Assert.Single(game.Supports).Volunteers, Assert.Single(game.Supports).TensionPerMonth));
        Assert.Equal(CommandResult.NotYourDivision, game.Execute(new MoveDivision(Green, chosen, Province(3))));
        Assert.Equal(CommandResult.Accepted, game.Execute(new MoveDivision(Blue, chosen, Province(3))));
        Assert.Equal(CommandResult.NotYourDivision, game.Execute(new SendVolunteers(Blue, chosen, Red)));

        game.Execute(new MakeOffer(Blue, Red, OfferKind.StatusQuoPeace));
        Assert.Equal(CommandResult.Accepted, game.Execute(new AnswerOffer(Red, Blue, OfferKind.StatusQuoPeace, true)));
        Run(game, 1);

        var home = game.Divisions.Single(division => division.Id == chosen);
        Assert.Equal((Green, null, Province(4)), (home.Owner, home.Origin, home.Location));
        Assert.Empty(game.Supports);
        Assert.Contains(game.TakeEvents(), happened => happened is SupportEnded { Volunteers: 1 });
    }

    [Fact]
    public void Volunteers_need_a_reason_and_a_country_that_can_spare_them()
    {
        var game = AtWar((Foot, 4), 9);
        var own = game.Divisions.Where(division => division.Owner == Green).Select(division => division.Id).ToArray();

        game.Execute(new MoveDivision(Green, own[0], Province(5)));
        Assert.Equal(CommandResult.NotReady, game.CheckSupport(new SendVolunteers(Green, own[0], Blue)));
        Assert.Equal(CommandResult.NotAtWar, game.CheckSupport(new SendVolunteers(Green, own[1], Yellow)));
        Assert.Equal(CommandResult.NoSuchSupport, game.CheckSupport(new RecallVolunteers(Green, Blue)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SendVolunteers(Green, own[1], Blue)));
        Assert.Equal(CommandResult.TooManyVolunteers, game.Execute(new SendVolunteers(Green, own[2], Blue)));

        Assert.Equal(CommandResult.Accepted, game.Execute(new RecallVolunteers(Green, Blue)));
        Assert.All(game.Divisions.Where(division => own.Contains(division.Id)), division => Assert.Equal(Green, division.Owner));

        game.Execute(new DeclareWar(Yellow, Green));
        Assert.Equal(CommandResult.OwnWar, game.CheckSupport(new SendVolunteers(Green, own[2], Blue)));
    }

    [Fact]
    public void Fallen_volunteers_are_missed_at_home()
    {
        // One division of volunteers stands alone in the way of many tanks and cannot retreat.
        var world = World("RRBGGG");
        world = world with
        {
            UnitTypes = [.. world.UnitTypes.Select(type => type with { Soldiers = 1000 })],
            Divisions =
            [
                .. Enumerable.Range(1, 12).Select(i => new DivisionDefinition(new(i), $"{i}.", $"{i}.", Tank, Red, Province(1))),
                .. Enumerable.Range(13, 8).Select(i => new DivisionDefinition(new(i), $"{i}.", $"{i}.", Foot, Green, Province(4))),
            ],
        };
        var game = new GameSimulation(world, Red);
        game.Execute(new DeclareWar(Red, Blue));
        game.Execute(new SendVolunteers(Green, new(13), Blue));

        for (var i = 1; i <= 12; i++)
        {
            game.Execute(new MoveDivision(Red, new(i), Province(2)));
        }

        Run(game, 20 * Day);

        var economies = game.CreateSnapshot().Economies.ToDictionary(economy => economy.Country);
        Assert.DoesNotContain(game.Divisions, division => division.Id == new DivisionId(13));
        Assert.Equal(1000, economies[Green].Fallen);
        Assert.Equal(0, economies[Blue].Fallen);
    }

    [Fact]
    public void Volunteers_of_a_country_that_gives_up_stay_where_they_are()
    {
        var world = Create("RRYYGGBB", [.. Enumerable.Repeat((Foot, 4), 8), .. Enumerable.Repeat((Tank, 3), 30)], _ => 4);
        var game = new GameSimulation(world, Yellow);
        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SendVolunteers(Green, new(1), Blue)));
        game.Execute(new DeclareWar(Yellow, Green));

        foreach (var target in new[] { 4, 5 })
        {
            for (var i = 9; i <= 38; i++)
            {
                game.Execute(new MoveDivision(Yellow, new(i), Province(target)));
            }

            Run(game, 12 * Day);
        }

        Assert.Contains(game.TakeEvents(), happened => happened is CountrySurrendered { Country.Value: "country.g" });
        Assert.Empty(game.Supports);
        Assert.All(game.Divisions, division => Assert.Null(division.Origin));
        Assert.Equal(Blue, game.Divisions.Single(division => division.Id == new DivisionId(1)).Owner);
    }

    [Fact]
    public void Support_becomes_known_and_strains_the_relation()
    {
        var game = AtWar();
        game.Execute(new SetSupport(Green, Blue, 20, 20));
        Run(game, 3 * Month);
        Assert.DoesNotContain(game.TakeEvents(), happened => happened is SupportRevealed);
        Assert.DoesNotContain(RelationReasonKind.Meddled, Kinds(game, Red, Green));
        Assert.Contains(RelationReasonKind.Favoured, Kinds(game, Blue, Green));

        Run(game, Month + 1);

        Assert.Contains(game.TakeEvents(), happened => happened is SupportRevealed { Supporter.Value: "country.g", Recipient.Value: "country.b", Against.Value: "country.r" });
        Assert.Contains(game.News, item => item is { Kind: NewsKind.Support, First.Value: "country.g", Second.Value: "country.r", Subject: "country.b" });
        Assert.Contains(RelationReasonKind.Meddled, Kinds(game, Red, Green));

        // Without help it is forgotten slowly.
        var before = Assert.Single(game.Supports).Support.Tension;
        game.Execute(new SetSupport(Green, Blue, 0, 0));
        Run(game, Month);
        Assert.Equal(before - 20, Assert.Single(game.Supports).Support.Tension);
        Run(game, 12 * Month);
        Assert.Empty(game.Supports);
    }

    [Fact]
    public void Too_much_support_breaks_treaties_and_leads_to_war()
    {
        // Red is far stronger than Yellow. It can reach it by sea, but Blue not at all.
        var world = World("RRGBBYY", new TreatyDefinition(TreatyKind.NonAggression, Red, Yellow, GameTime.Start, null)) with
        {
            Divisions = [.. Enumerable.Range(1, 6).Select(i => new DivisionDefinition(new(i), $"{i}.", $"{i}.", Foot, i < 6 ? Red : Yellow, Province(i < 6 ? 0 : 5)))],
        };
        world = world.WithSeas([[0, 5]]);
        var start = new GameSimulation(world, Yellow).CreateSnapshot();
        var game = new GameSimulation(world, start with
        {
            Treaties = [new(TreatyKind.NonAggression, Red, Yellow, null)],
            Wars = [new(Blue, Red, GameTime.Start)],
            Supports = [new(Yellow, Blue, GameTime.Start, 20, 20, ForeignSupport.Full - 50)],
        });

        Run(game, 3 * Month);

        var events = game.TakeEvents();
        Assert.Contains(events, happened => happened is SupportEscalated { Against.Value: "country.r" });
        Assert.Contains(events, happened => happened is WarDeclared { Attacker.Value: "country.r", Defender.Value: "country.y" });
        Assert.DoesNotContain(game.CreateSnapshot().Treaties, treaty => treaty.Kind == TreatyKind.NonAggression && treaty.First == Red && treaty.Second == Yellow);
    }

    [Fact]
    public void Help_makes_a_movement_grow_faster()
    {
        var data = Colony() with { Divisions = [new(new(1), "1.", "1.", Foot, Blue, Province(4))] };
        var alone = new GameSimulation(data, Blue);
        var helped = new GameSimulation(data, Blue);
        Assert.Equal(CommandResult.InvalidCountry, helped.CheckSupport(new SetSupport(Red, Red, 10, 10)));
        Assert.Equal(CommandResult.AlreadyAtWar, helped.CheckSupport(new SetSupport(Red, Native, 10, 10)));
        Assert.Equal(CommandResult.Accepted, helped.Execute(new SetSupport(Blue, Native, 20, 20)));
        Assert.InRange(Assert.Single(helped.Supports).UnrestPerMonth, 1, 8);
        Assert.Equal(CommandResult.NotAtWar, helped.CheckSupport(new SendVolunteers(Blue, new(1), Native)));

        Run(alone, 3 * Year);
        Run(helped, 3 * Year);

        Assert.True(Assert.Single(helped.Unrest).Percent >= Assert.Single(alone.Unrest).Percent + 3);

        // The free country is grateful, and the support is over.
        helped.Execute(new ReleaseCountry(Red, Native, false));
        Run(helped, 1);
        Assert.Empty(helped.Supports);
        Assert.Contains(RelationReasonKind.Favoured, Kinds(helped, Native, Blue));
    }

    [Fact]
    public void The_computer_helps_the_enemies_of_its_rival()
    {
        var world = Create("RRRBBGG", [.. Enumerable.Repeat((Foot, 2), 12)], _ => 4) with { Order = new WorldOrder(GameTime.Start, 3) };
        var start = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, start with
        {
            Wars = [new(Blue, Red, GameTime.Start)],
            Memories = [new(Green, Red, MemoryKind.Attacked, GameTime.Start)],
        });

        Run(game, 2 * Month);

        var info = Assert.Single(game.Supports);
        Assert.Equal((Green, Blue, true), (info.Support.Supporter, info.Support.Recipient, info.Support.IsActive));
    }

    [Fact]
    public void A_running_game_with_support_continues_exactly()
    {
        // Red and Blue cannot reach each other, so the war goes on.
        var world = Create("RRGGBB", [.. Enumerable.Repeat((Foot, 2), 8)], _ => 4);
        var running = new GameSimulation(world, Green);
        running.Execute(new DeclareWar(Red, Blue));
        running.Execute(new SetSupport(Green, Blue, 10, 5));
        running.Execute(new SendVolunteers(Green, running.Divisions.First(division => division.Owner == Green).Id, Blue));
        Run(running, 20 * Day);
        Assert.NotEmpty(running.Supports);

        var loaded = new GameSimulation(world, running.CreateSnapshot());
        Run(running, 40 * Day);
        Run(loaded, 40 * Day);

        Assert.Equivalent(running.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    [Fact]
    public void Contradictory_support_is_rejected()
    {
        var data = War((Foot, 4), 1);
        var start = new GameSimulation(data, Green).CreateSnapshot();
        void Rejects(GameSnapshot snapshot) => Assert.Throws<ArgumentException>(() => new GameSimulation(data, snapshot));

        Rejects(start with { Supports = [new(Green, Green, GameTime.Start, 5, 5)] });
        Rejects(start with { Supports = [new(Green, Blue, GameTime.Start, ForeignSupport.MostPercent + 1, 5)] });
        Rejects(start with { Supports = [new(Green, Blue, GameTime.Start, 5, 5, ForeignSupport.Full + 1)] });
        Rejects(start with { Supports = [new(Green, Blue, GameTime.Start, 5, 5), new(Green, Blue, GameTime.Start, 5, 5)] });
        Rejects(start with { Divisions = [start.Divisions[0] with { Owner = Blue, Origin = Green }] });
    }

    private static RelationReasonKind[] Kinds(GameSimulation game, CountryId country, CountryId other) =>
        [.. game.GetRelation(country, other).Reasons.Select(reason => reason.Kind)];

    private static void SignAlliance(GameSimulation game, CountryId first, CountryId second)
    {
        game.Execute(new MakeOffer(first, second, OfferKind.Alliance));
        game.Execute(new AnswerOffer(second, first, OfferKind.Alliance, true));
    }

    /// <summary>Every province has some industry, so that there are taxes.</summary>
    private static WorldData World(string map, params TreatyDefinition[] treaties) => Create(map, [], _ => 4, null, treaties);

    private static WorldData War((UnitTypeId Type, int Province) unit, int count) =>
        Create("RRBBGGYY", [.. Enumerable.Repeat(unit, count)], _ => 4);

    /// <summary>Red fights against Blue, and Green, which is led by the player, watches.</summary>
    private static GameSimulation AtWar((UnitTypeId Type, int Province) unit = default, int count = 0)
    {
        var game = new GameSimulation(War(unit, count), Green);
        game.Execute(new DeclareWar(Red, Blue));
        return game;
    }

    /// <summary>In two provinces of Red the people want a country of their own.</summary>
    private static WorldData Colony()
    {
        var world = World("RRRBBBB") with { Order = new WorldOrder(GameTime.Start, 0) };
        return world with
        {
            Countries = [.. world.Countries, world.Countries[0] with { Id = Native, Playable = false, CapitalProvince = Province(1) }],
            Colonies = [new(Native, GameTime.Start, new GameTime(20 * Year), [Province(1), Province(2)])],
        };
    }

    private static void Run(GameSimulation game, int hours) =>
        Assert.Equal(hours, game.Advance(hours, TestContext.Current.CancellationToken));
}

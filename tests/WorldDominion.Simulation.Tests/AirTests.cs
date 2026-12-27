using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Aircraft: airfields, missions, range, fighters against bombers, and what bombs do. They attack at noon.</summary>
public class AirTests
{
    private const int Day = 24;
    private const int AfterAttack = 13;

    [Fact]
    public void Aircraft_have_the_mission_that_fits_their_type()
    {
        var game = Start("RB", [], [(Fighter, 0), (Raider, 0), (Bomber, 1)]);

        Assert.Equal([AirMission.Superiority, AirMission.GroundSupport, AirMission.Bombing], game.Divisions.Select(wing => wing.Mission));
        Assert.Equal((0, 2), (game.GetCountry(Red).DivisionCount, game.GetCountry(Red).WingCount));
    }

    [Fact]
    public void Wings_fly_straight_to_an_airfield_of_their_side()
    {
        // Green lies in between, but nobody can stop aircraft there.
        var game = Start("RGRB", [], [(Fighter, 0)]);

        Assert.Equal(CommandResult.NoAccess, Move(game, 1, 1));
        Assert.Equal(CommandResult.NoAccess, Move(game, 1, 3));
        Assert.Equal(CommandResult.Accepted, Move(game, 1, 2));
        Assert.Equal([Province(2)], Get(game, 1).Path);

        // 222 km at 100 km per hour.
        Run(game, 2);
        Assert.Equal(Province(0), Get(game, 1).Location);
        Run(game, 1);
        Assert.Equal(Province(2), Get(game, 1).Location);
    }

    [Theory]
    [InlineData(0, CommandResult.NoAirfield)]
    [InlineData(1, CommandResult.Accepted)]
    public void Airfields_have_room_for_two_wings_and_one_more_for_each_factory(int factories, CommandResult third)
    {
        var game = new GameSimulation(
            Create("RR", [], province => province == 1 ? factories : 0).WithWings((Fighter, 0), (Fighter, 0), (Fighter, 0)), Red);

        Assert.Equal(CommandResult.Accepted, Move(game, 1, 1));
        Assert.Equal(CommandResult.Accepted, Move(game, 2, 1));
        Assert.Equal(third, Move(game, 3, 1));
        Assert.Equal(2 + factories, game.GetProvince(Province(1)).MaxWings);
        Assert.Equal(2 + factories, game.GetProvince(Province(1)).WingCount);
    }

    [Fact]
    public void Only_wings_get_missions_and_they_join_no_army_group()
    {
        var game = Start("RB", [(Foot, 0)], [(Fighter, 0), (Fighter, 1)]);

        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetAirMission(Red, new(1), AirMission.Bombing)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetAirMission(Red, new(2), (AirMission)99)));
        Assert.Equal(CommandResult.NotYourDivision, game.Execute(new SetAirMission(Red, new(3), AirMission.Rest)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetAirMission(Red, new(2), AirMission.Bombing)));
        Assert.Equal(AirMission.Bombing, Get(game, 2).Mission);
        Assert.Equal(CommandResult.AtSea, game.Execute(new CreateArmyGroup(Red, [new(1), new(2)])));
    }

    [Fact]
    public void Attack_aircraft_weaken_the_enemy_in_a_battle()
    {
        var helped = Battle([(Raider, 0)]);
        var alone = Battle([]);

        var raid = Assert.Single(helped.AirRaids);
        Assert.Equal(
            (Red, (PlaceId)Province(0), (PlaceId)Province(2), AirMission.GroundSupport, 1, 100),
            (raid.Owner, raid.From, raid.Target, raid.Mission, raid.Wings, raid.SuccessPercent));
        Assert.Empty(alone.AirRaids);
        Assert.True(Get(helped, 2).Strength < Get(alone, 2).Strength);
        Assert.True(Get(helped, 2).Organisation < Get(alone, 2).Organisation);
        Assert.Equal(Get(helped, 1).Strength, Get(alone, 1).Strength);
        Assert.True(Get(helped, 3).Organisation < DivisionCondition.Full);
    }

    [Theory]
    [InlineData("RRRB", 0, false)]
    [InlineData("RRRB", 1, true)]
    public void Targets_must_be_within_range(string map, int airfield, bool attacks)
    {
        var game = AtWar(new GameSimulation(Create(map, [], _ => 5).WithWings((Bomber, airfield)), Red));

        Run(game, AfterAttack);

        Assert.Equal(attacks, game.AirRaids.Count == 1);
    }

    [Fact]
    public void Wings_at_rest_or_on_their_way_do_not_attack()
    {
        var game = AtWar(new GameSimulation(Create("RRB", [], _ => 5).WithWings((Bomber, 0), (Bomber, 1)), Red));
        game.Execute(new SetAirMission(Red, new(1), AirMission.Rest));
        Run(game, 11);
        Move(game, 2, 0);

        Run(game, 2);

        Assert.Empty(game.AirRaids);
    }

    [Fact]
    public void Bombs_stop_factories_until_they_are_repaired()
    {
        var game = AtWar(new GameSimulation(Create("RB", [], province => province == 1 ? 2 : 0).WithWings((Bomber, 0), (Bomber, 0)), Red));
        var output = game.GetCountry(Blue).Economy.DailyOutput;

        Run(game, 20 * Day);

        var damage = game.GetProvince(Province(1)).DamagePercent;
        Assert.InRange(damage, 25, 80);
        Assert.Equal(2, game.GetProvince(Province(1)).Industry);
        Assert.True(game.GetCountry(Blue).Economy.DailyOutput < output);
        var news = game.TakeEvents().OfType<FactoriesBombed>().First();
        Assert.Equal((Province(1), Red), (news.Province, news.By));
        Assert.InRange(news.Percent, 25, 49);

        game.Execute(new SetAirMission(Red, new(1), AirMission.Rest));
        game.Execute(new SetAirMission(Red, new(2), AirMission.Rest));
        Run(game, 161 * Day);
        Assert.Equal(0, game.GetProvince(Province(1)).DamagePercent);
        Assert.Empty(game.CreateSnapshot().Damage);
    }

    [Fact]
    public void Bombers_attack_the_largest_industry_together_until_enough_of_it_stands_still()
    {
        var game = AtWar(new GameSimulation(
            Create("RBB", [], province => province == 2 ? 1 : 2).WithWings((Bomber, 0), (Bomber, 0)), Red));

        Run(game, AfterAttack);
        Assert.Equal((Province(1), 2), (Assert.Single(game.AirRaids).Target.Province, game.AirRaids[0].Wings));
        Run(game, 20 * Day);
        Assert.True(game.GetProvince(Province(1)).DamagePercent >= 70);
        Assert.True(game.GetProvince(Province(2)).DamagePercent > 0);
    }

    [Fact]
    public void Fighters_stop_a_part_of_the_attackers_and_shoot_them_down()
    {
        var open = Bomb([]);
        var guarded = Bomb([(Fighter, 1)]);

        Assert.Equal(100, Assert.Single(open.AirRaids).SuccessPercent);

        // Fighters have eight times the power of the bomber against aircraft: 100 - 80 * 8 / 9.
        Assert.Equal(29, Assert.Single(guarded.AirRaids).SuccessPercent);
        Assert.True(Damage(guarded) < Damage(open));
        Assert.True(Get(guarded, 1).Strength < Get(open, 1).Strength);
        Assert.True(Get(guarded, 2).Strength < DivisionCondition.Full);

        static GameSimulation Bomb((UnitTypeId, int)[] guards)
        {
            var game = AtWar(new GameSimulation(Create("RB", [], _ => 1).WithWings([(Bomber, 0), .. guards]), Red));
            Run(game, AfterAttack);
            return game;
        }

        static int Damage(GameSimulation game) => Assert.Single(game.CreateSnapshot().Damage).Permille;
    }

    [Fact]
    public void Own_fighters_protect_the_attackers()
    {
        var game = AtWar(new GameSimulation(Create("RB", [], _ => 1).WithWings((Bomber, 0), (Fighter, 0), (Fighter, 1)), Red));

        Run(game, AfterAttack);

        // 45 own against 40 hostile power.
        Assert.Equal(100 - (80 * 40 / 85), Assert.Single(game.AirRaids).SuccessPercent);
    }

    [Fact]
    public void Aircraft_attack_ships()
    {
        var world = Create("RGB", []).WithSeas([[0, 2]], ('B', 0)).WithWings((Raider, 0));
        var game = AtWar(new GameSimulation(world, Red));
        game.Execute(new SetAirMission(Red, new(2), AirMission.NavalStrike));

        Run(game, AfterAttack);

        Assert.Equal((PlaceId)Sea(0), Assert.Single(game.AirRaids).Target);
        Assert.True(Get(game, 1).Strength < DivisionCondition.Full);
    }

    [Fact]
    public void Wings_hold_no_province_and_leave_a_lost_airfield()
    {
        var game = AtWar(Start("RRB", [(Tank, 2)], [(Fighter, 1)], Blue));
        game.Execute(new MoveDivision(Blue, new(1), Province(1)));

        Run(game, 12);
        Assert.Equal(Blue, game.World.GetController(Province(1)));
        Run(game, 3);

        Assert.Equal(Province(0), Get(game, 2).Location);
        Assert.InRange(Get(game, 2).Strength, 7000, 8100);
    }

    [Fact]
    public void Wings_without_any_airfield_in_reach_are_lost()
    {
        // The rest of Red is too far away.
        var game = AtWar(Start("RGGGGGGGRB", [(Tank, 9)], [(Fighter, 8)], Blue));
        game.Execute(new MoveDivision(Blue, new(1), Province(8)));

        Run(game, 14);

        Assert.Contains(game.TakeEvents(), happened => happened is DivisionDestroyed { Owner.Value: "country.r" });
    }

    [Fact]
    public void Aircraft_need_fuel_only_when_they_fly()
    {
        var fuel = new GoodId("good.fuel");
        var world = Create("RB", [], province => province == 0 ? 5 : 0).WithWings((Fighter, 0));
        world = world with
        {
            Goods = [new(fuel, "Treibstoff", 4, 0, [])],
            UnitTypes = [.. world.UnitTypes.Select(type => type.Id == Fighter ? type with { DailyNeeds = [new(fuel, 1)] } : type)],
        };

        var game = new GameSimulation(world, Red);
        Run(game, 2 * Day);
        Assert.False(game.GetCountry(Red).Economy.LacksFuel);

        // Nobody finds any fuel here, so the first stock is soon used up.
        AtWar(game);
        Run(game, 60 * Day);
        Assert.True(game.GetCountry(Red).Economy.LacksFuel);
        game.Execute(new SetAirMission(Red, new(1), AirMission.Rest));
        Run(game, Day);
        Assert.False(game.GetCountry(Red).Economy.LacksFuel);
    }

    [Fact]
    public void An_air_war_continues_exactly_like_the_original_after_saving()
    {
        var world = Create("RRRBBB", [(Foot, 0), (Foot, 1), (Foot, 2), (Tank, 2), (Foot, 3), (Foot, 4), (Tank, 5)], _ => 9, new AiProfile(50, GameTime.Start))
            .WithWings((Fighter, 0), (Raider, 1), (Bomber, 1), (Fighter, 3), (Raider, 4), (Bomber, 5));
        var original = new GameSimulation(world with { Countries = [.. world.Countries, Observer] }, Observer.Id);
        original.Execute(new DeclareWar(Red, Blue));
        Run(original, (9 * Day) + 5);
        var copy = new GameSimulation(world with { Countries = [.. world.Countries, Observer] }, original.CreateSnapshot());

        Assert.NotEmpty(original.CreateSnapshot().Damage);
        for (var i = 0; i < 10; i++)
        {
            Run(original, 3 * Day);
            Run(copy, 3 * Day);
            Assert.Equivalent(original.CreateSnapshot(), copy.CreateSnapshot(), strict: true);
        }
    }

    [Fact]
    public void Impossible_aircraft_and_damage_in_saved_games_are_rejected()
    {
        var world = Create("RRB", [(Foot, 0)]).WithSeas([[0, 1]]).WithWings((Fighter, 0));
        var start = new GameSimulation(world, Red).CreateSnapshot();
        var (foot, wing) = (start.Divisions[0], start.Divisions[1]);

        Rejects(start with { Divisions = [foot with { Mission = AirMission.Bombing }, wing] });
        Rejects(start with { Divisions = [foot, wing with { Mission = (AirMission)99 }] });
        Rejects(start with { Divisions = [foot, wing with { Location = Sea(0) }] });
        Rejects(start with { Divisions = [foot, wing with { Path = [Province(1), Province(0)], StageHoursLeft = 1 }] });
        Rejects(start with { Divisions = [foot, wing with { Path = [Sea(0)], StageHoursLeft = 1 }] });
        Rejects(start with { Damage = [new(Province(0), 0)] });
        Rejects(start with { Damage = [new(Province(0), 1000)] });
        Rejects(start with { Damage = [new(new("province.unknown"), 5)] });

        void Rejects(GameSnapshot snapshot) => Assert.Throws<ArgumentException>(() => new GameSimulation(world, snapshot));
    }

    [Fact]
    public void Older_games_get_the_aircraft_of_the_scenario_with_todays_equipment()
    {
        var jet = new UnitTypeId("unit.jet");
        var (biplane, engine) = (new TechnologyId("tech.biplane"), new TechnologyId("tech.jet"));
        var world = Create("RB", [(Foot, 0)]).WithWings((Fighter, 0), (Fighter, 1));
        world = world with
        {
            Technologies =
            [
                new(biplane, "Doppeldecker", string.Empty, ResearchBranch.Air, 1930, 100, [], [], [], false),
                new(engine, "Strahltriebwerk", string.Empty, ResearchBranch.Air, 1945, 100, [biplane], [], [], false),
                new(new("tech.radio"), "Funk", string.Empty, ResearchBranch.Electronics, 1930, 100, [], [], [], false),
            ],
            Countries = [.. world.Countries.Select(country => country with { Research = new ResearchProfile(1933, []) })],
            UnitTypes =
            [
                .. world.UnitTypes.Select(type => type.Id == Fighter ? type with { Requires = biplane, Successor = jet } : type),
                new(jet, "Strahljäger", UnitSymbol.Fighter, 4800, 10, 80, 300, "Jagdgeschwader", "JG", 0, [], [], Requires: engine, Range: 500),
            ],
        };
        var start = new GameSimulation(world, Red).CreateSnapshot();
        var old = start with
        {
            LacksAirForces = true,
            Time = new GameTime(20 * 365 * Day),
            Divisions = [start.Divisions[0]],
            NextDivision = new(2),
            Owners = [.. start.Owners.Select(owner => owner with { Country = Red, Controller = Red })],
            Research = [.. start.Research.Select(research => research with { Known = [] })],
        };

        var game = new GameSimulation(world, old);

        // Blue does not exist any more. Other branches stay as they were.
        Assert.Equal([1, 2], game.Divisions.Select(division => division.Id.Value));
        Assert.Equal(jet, Get(game, 2).Type.Id);
        Assert.Equal(AirMission.Superiority, Get(game, 2).Mission);
        Assert.Equal([biplane, engine], game.CreateSnapshot().Research.Single(research => research.Country == Red).Known);
        Assert.Equal(new DivisionId(3), game.CreateSnapshot().NextDivision);
        Assert.False(game.CreateSnapshot().LacksAirForces);
    }

    [Fact]
    public void The_computer_brings_its_aircraft_to_the_front()
    {
        // Red is led by the computer. The front is out of reach from its capital.
        var game = new GameSimulation(
            Create("RRRRRRB", [(Foot, 5), (Foot, 5), (Foot, 6)], _ => 3).WithWings((Fighter, 0), (Raider, 0), (Raider, 0)), Blue);
        game.Execute(new DeclareWar(Blue, Red));

        Run(game, 8 * Day);

        Assert.All(game.Divisions.Where(division => division.Type.Id == Raider), wing => Assert.Equal(Province(4), wing.Location));
    }

    [Fact]
    public void An_ally_that_stays_out_of_the_war_has_no_front()
    {
        // Green has the larger army at the border of Blue, but it is at peace.
        var world = Create("GGGBRRRRR", [(Foot, 2), (Foot, 2), (Foot, 2), (Foot, 4)], _ => 3).WithWings((Raider, 6));
        var game = new GameSimulation(world with
        {
            UnitTypes = [.. world.UnitTypes.Select(type => type.IsAir ? type with { Range = 400 } : type)],
        }, Blue);
        game.Execute(new DeclareWar(Blue, Red));
        var war = game.CreateSnapshot();
        game = new GameSimulation(world with
        {
            UnitTypes = [.. world.UnitTypes.Select(type => type.IsAir ? type with { Range = 400 } : type)],
        }, war with { Treaties = [new Treaty(TreatyKind.Alliance, Green, Red, null)] });

        Run(game, 4 * Day);

        Assert.True(game.IsAtWar(Red, Blue) && !game.IsAtWar(Green, Blue));
        Assert.InRange(int.Parse(Get(game, 5).Location.Value[^1..], System.Globalization.CultureInfo.InvariantCulture), 4, 6);
    }

    [Fact]
    public void The_computer_builds_aircraft_in_proportion_to_its_army()
    {
        // Green keeps the enemies apart, so the war only makes both of them arm.
        var game = AtWar(new GameSimulation(
            Create("RGB", [.. Enumerable.Repeat((Foot, 0), 12)], province => province == 0 ? 60 : 1).WithWings(), Blue));

        Run(game, 200 * Day);

        var red = game.GetCountry(Red);
        Assert.InRange(red.WingCount, 4, (red.DivisionCount / 3) + 1);
        Assert.True(game.Divisions.Where(division => division.Type.IsAir).Select(division => division.Type.Symbol).Distinct().Count() >= 2);
    }

    /// <summary>A country without provinces, so that the computer leads all others.</summary>
    private static CountryDefinition Observer { get; } =
        Create("X", []).Countries[0] with { Id = new("country.observer"), CapitalProvince = Province(0) };

    /// <summary>Red attacks a blue division for some hours, until the aircraft have attacked once.</summary>
    private static GameSimulation Battle((UnitTypeId Type, int Province)[] wings)
    {
        var game = AtWar(Start("RRB", [(Foot, 1), (Foot, 2)], wings));
        Move(game, 1, 2);
        Run(game, AfterAttack);
        return game;
    }

    private static GameSimulation AtWar(GameSimulation game)
    {
        Assert.Equal(CommandResult.Accepted, game.Execute(game.Player == Red ? new DeclareWar(Red, Blue) : new DeclareWar(Blue, Red)));
        return game;
    }

    private static GameSimulation Start(
        string map, (UnitTypeId Type, int Province)[] divisions, (UnitTypeId Type, int Province)[] wings, CountryId? player = null) =>
        new(Create(map, divisions).WithWings(wings), player ?? Red);

    private static CommandResult Move(GameSimulation game, int division, int province) =>
        game.Execute(new MoveDivision(Red, new(division), Province(province)));

    private static DivisionInfo Get(GameSimulation game, int division) => game.Divisions.Single(info => info.Id == new DivisionId(division));

    private static void Run(GameSimulation game, int hours) =>
        Assert.Equal(hours, game.Advance(hours, TestContext.Current.CancellationToken));
}

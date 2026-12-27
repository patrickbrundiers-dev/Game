using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Terrain, weather, rivers and fortifications. The player leads Red.</summary>
public class LandTests
{
    private const string Dry = "DDDDDDDDDDDD";

    /// <summary>The game begins in February.</summary>
    private const string SnowUntilMarch = "SSDDDDDDDDDD";

    private static readonly TerrainId Plains = new("terrain.plains");
    private static readonly TerrainId Mountains = new("terrain.mountains");

    private static readonly LandDefinition Rules = new(
        [new(Mountains, "Gebirge", 40, 25, 200), new(Plains, "Ebene", 0, 0, 100)],
        [new(GroundCondition.Mud, "Schlamm", 15, 170, 75), new(GroundCondition.Snow, "Schnee", 20, 130, 50)],
        [],
        20,
        new FortificationDefinition(10, 7, 50, []));

    [Fact]
    public void Marches_take_longer_in_the_mountains()
    {
        var world = World("RRRR", [(Foot, 0), (Foot, 2)], (1, province => province with { Terrain = Mountains }));
        var game = new GameSimulation(world, Red);
        Move(game, 1, 1);
        Move(game, 2, 3);

        // 111 km at 24 km a day are 111 hours. Half of the way to the mountains takes twice as long.
        Assert.Equal((166, 111), (Get(game, 1).StageHours, Get(game, 2).StageHours));
    }

    [Fact]
    public void Snow_and_mud_slow_down_only_as_long_as_they_last()
    {
        var world = World("RRR", [(Foot, 0)], (1, province => province with { Climate = SnowUntilMarch }));
        var game = new GameSimulation(world, Red);
        Assert.Equal((GroundCondition.Snow, "Schnee"), (game.GetProvince(Province(1)).Ground, game.GetProvince(Province(1)).Weather?.Name));
        Move(game, 1, 1);
        Assert.Equal(144, Get(game, 1).StageHours);

        Run(game, 28 * 24);
        Assert.Equal((GroundCondition.Dry, null), (game.GetProvince(Province(1)).Ground, game.GetProvince(Province(1)).Weather));
        Assert.Equal(Province(1), Get(game, 1).Location);
        Move(game, 1, 0);
        Assert.Equal(111, Get(game, 1).StageHours);
    }

    [Fact]
    public void A_march_that_began_in_the_snow_can_be_saved_after_the_thaw()
    {
        var world = World("RRR", [(Foot, 0)], (1, province => province with { Climate = SnowUntilMarch }));
        var game = new GameSimulation(world, Red);
        Run(game, (28 * 24) - 2);
        Move(game, 1, 1);
        Run(game, 5);
        Assert.True(Get(game, 1).StageHoursLeft > Get(game, 1).StageHours);

        var loaded = new GameSimulation(world, game.CreateSnapshot());

        Run(game, 200);
        Run(loaded, 200);
        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
        Assert.Equal(Province(1), Get(loaded, 1).Location);
    }

    [Theory]
    [InlineData(Dry, false, 0, false, 0)]
    [InlineData(Dry, true, 0, false, 40)]
    [InlineData(SnowUntilMarch, false, 0, false, 20)]
    [InlineData(Dry, false, 3, false, 21)]
    [InlineData(SnowUntilMarch, true, 10, true, 80)]
    public void Every_obstacle_takes_its_part_of_the_attack(string climate, bool isMountainous, int fortification, bool hasRiver, int penalty)
    {
        var world = World("RRBB", [(Foot, 1), (Foot, 2)], (2, province => province with
        {
            Climate = climate,
            Terrain = isMountainous ? Mountains : Plains,
            Fortification = fortification,
        }));
        world = world with { Land = Rules with { Rivers = hasRiver ? [new(Province(1), Province(2))] : [] } };

        var (hard, open) = (DamageAfterADay(world), DamageAfterADay(World("RRBB", [(Foot, 1), (Foot, 2)])));

        // Every hour is rounded down.
        Assert.Equal(open * (100 - penalty) / 100.0, hard, 24.0);
        if (!hasRiver)
        {
            Assert.Equal(penalty, new GameSimulation(world, Red).GetProvince(Province(2)).AttackPenalty);
        }
    }

    [Fact]
    public void Rivers_and_vehicles_count_only_for_those_whom_they_concern()
    {
        GoodDefinition fuel = new(new("good.fuel"), "Treibstoff", 1, 0, []);
        var plain = World("RRBB", [(Tank, 1), (Foot, 2)]);
        plain = plain with
        {
            Goods = [fuel],
            UnitTypes = [.. plain.UnitTypes.Select(type => type.Id == Tank ? type with { DailyNeeds = [new(fuel.Id, 1)] } : type)],
        };
        var mountains = plain with { Provinces = [.. plain.Provinces.Select((province, i) => i == 2 ? province with { Terrain = Mountains } : province)] };
        var river = plain with { Land = Rules with { Rivers = [new(Province(1), Province(2))] } };
        var elsewhere = plain with { Land = Rules with { Rivers = [new(Province(2), Province(3))] } };
        var open = DamageAfterADay(plain);

        Assert.Equal(open * 0.35, DamageAfterADay(mountains), open * 0.02);
        Assert.Equal(open * 0.8, DamageAfterADay(river), open * 0.02);
        Assert.Equal(open, DamageAfterADay(elsewhere));
        Assert.Equal([Province(1)], new GameSimulation(river, Red).GetProvince(Province(2)).Rivers);
    }

    [Fact]
    public void Troops_recover_more_slowly_in_the_snow()
    {
        var world = World("RR", [(Foot, 0), (Foot, 1)], (1, province => province with { Climate = SnowUntilMarch }));
        var fresh = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, fresh with { Divisions = [.. fresh.Divisions.Select(division => division with { Organisation = 1000 })] });

        Run(game, 24);

        Assert.Equal((Get(game, 1).Organisation - 1000) / 2.0, Get(game, 2).Organisation - 1000, 1.0);
    }

    [Fact]
    public void Fortifications_are_built_at_home_up_to_the_highest_level()
    {
        var game = new GameSimulation(World("RRB", [], (1, province => province with { Fortification = 8 })), Red);
        Assert.Equal(CommandResult.UnknownProvince, game.Execute(new BuildFortification(Red, new("province.x"))));
        Assert.Equal(CommandResult.NotYourProvince, game.Execute(new BuildFortification(Red, Province(2))));
        Assert.Equal(CommandResult.Accepted, game.Execute(new BuildFortification(Red, Province(1))));
        Assert.Equal(CommandResult.Accepted, game.Execute(new BuildFortification(Red, Province(1))));
        Assert.False(game.CanFortify(Province(1)));
        Assert.Equal(CommandResult.NoRoom, game.Execute(new BuildFortification(Red, Province(1))));
        Assert.True(game.CanFortify(Province(0)));

        // 50 days of work for 5 factories, twice.
        Run(game, 21 * 24);

        Assert.Equal((10, 10), (game.GetProvince(Province(1)).Fortification, game.GetProvince(Province(1)).MaxFortification));
        Assert.Equal([9, 10], game.TakeEvents().OfType<FortificationBuilt>().Select(built => built.Level));
        Assert.Equal([new ProvinceFortification(Province(1), 10)], game.CreateSnapshot().Fortifications);
        Assert.Equal(CommandResult.NoRoom, game.Execute(new BuildFortification(Red, Province(1))));
    }

    [Fact]
    public void A_world_without_such_rules_has_no_fortifications()
    {
        var game = new GameSimulation(Create("RR", [], _ => 10), Red);

        Assert.Equal(CommandResult.NoRoom, game.Execute(new BuildFortification(Red, Province(0))));
        Assert.Equal((0, 0), (game.GetProvince(Province(0)).AttackPenalty, game.GetProvince(Province(0)).MaxFortification));
    }

    [Fact]
    public void A_conquest_destroys_half_of_the_fortifications_and_a_saved_game_keeps_that()
    {
        var world = World("RRBBBB", [(Tank, 1)], (2, province => province with { Fortification = 5 }));
        var game = new GameSimulation(world, Red);
        game.Execute(new BuildFortification(Red, Province(0)));
        game.Execute(new DeclareWar(Red, Blue));
        Move(game, 1, 2);

        Run(game, 24);

        Assert.Equal(Red, game.World.GetController(Province(2)));
        Assert.Equal(2, game.GetProvince(Province(2)).Fortification);
        var loaded = new GameSimulation(world, game.CreateSnapshot());
        Assert.Equal(2, loaded.GetProvince(Province(2)).Fortification);
        Assert.True(Assert.Single(loaded.GetCountry(Red).Economy.Construction).IsFortification);
        Run(game, 300);
        Run(loaded, 300);
        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    [Fact]
    public void Impossible_levels_are_refused()
    {
        var world = World("RR", []);
        var game = new GameSimulation(world, Red).CreateSnapshot();

        Assert.Throws<ArgumentException>(() => new GameSimulation(world, game with { Fortifications = [new(Province(0), 11)] }));
        Assert.Throws<ArgumentException>(() => new GameSimulation(world, game with { Fortifications = [new(new("province.x"), 1)] }));
    }

    [Fact]
    public void The_computer_fortifies_its_border_with_a_strong_and_aggressive_neighbour()
    {
        // Red threatens Blue, but not Green, which is not its neighbour.
        var world = World("RRBBBGG", [(Tank, 0), (Tank, 0), (Tank, 0), (Foot, 2)]);
        world = world with
        {
            Countries = [.. world.Countries.Select(country => country.Id == Red ? country with { Ai = new AiProfile(80, new GameTime(1_000_000)) } : country)],
        };
        var game = new GameSimulation(world, Red);

        Run(game, 200 * 24);

        Assert.True(game.GetProvince(Province(2)).Fortification > 0);
        Assert.All([0, 1, 3, 4, 5, 6], province => Assert.Equal(0, game.GetProvince(Province(province)).Fortification));
        Assert.True(game.GetCountry(Blue).Economy.Industry > 30);
    }

    /// <summary>What the first division costs the second one if it attacks it for a day.</summary>
    private static int DamageAfterADay(WorldData world)
    {
        var game = new GameSimulation(world, Red);
        game.Execute(new DeclareWar(Red, Blue));
        Move(game, 1, 2);
        Run(game, 24);
        return DivisionCondition.Full - Get(game, 2).Organisation;
    }

    private static WorldData World(
        string map, (UnitTypeId Type, int Province)[] divisions, params (int Province, Func<ProvinceDefinition, ProvinceDefinition> Change)[] changes)
    {
        var world = Create(map, divisions, _ => 10);
        return world with
        {
            Provinces = [.. world.Provinces.Select((province, i) =>
                changes.Aggregate(province with { Terrain = Plains, Climate = Dry }, (result, change) => change.Province == i ? change.Change(result) : result))],
            Land = Rules,
        };
    }

    private static void Move(GameSimulation game, int division, int province) =>
        Assert.Equal(CommandResult.Accepted, game.Execute(new MoveDivision(Red, new(division), Province(province))));

    private static DivisionInfo Get(GameSimulation game, int division) => game.Divisions.Single(info => info.Id.Value == division);

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

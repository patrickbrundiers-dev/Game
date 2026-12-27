using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public class PopulationTests
{
    private const int Day = 24;
    private const int Year = 365 * Day;

    private static readonly PopulationRegionId Home = new("population.home");
    private static readonly PopulationRegionId Colony = new("population.colony");

    [Fact]
    public void Inhabitants_grow_as_their_region_does()
    {
        var game = Start("RRB", [new(1933, 2000)], []);
        var shrinking = Start("RB", [new(1933, -2000)], []);

        Run(game, 10 * Year);
        Run(shrinking, 10 * Year);

        // 100,000 people at 2 % per year, counted once a month, make a little more than 121,900.
        Assert.InRange(game.GetProvince(Province(0)).Population, 121_500, 122_500);
        Assert.InRange(shrinking.GetProvince(Province(0)).Population, 81_500, 82_500);
        Assert.Equal((2000, -2000), (game.GetProvince(Province(0)).Growth, shrinking.GetProvince(Province(0)).Growth));
        Assert.Equal((244, 2000), (game.GetCountry(Red).Economy.Population, game.GetCountry(Red).Economy.Growth));
    }

    [Fact]
    public void Growth_changes_evenly_between_two_years()
    {
        var game = Start("RB", [new(1934, 1000), new(1936, 3000)], []);

        Assert.Equal(1000, game.GetProvince(Province(0)).Growth);
        Run(game, 700 * Day);
        Assert.Equal(new DateTime(1935, 1, 2), game.CurrentTime.ToDateTime().Date);
        Assert.Equal(2000, game.GetProvince(Province(0)).Growth);
        Run(game, 2 * Year);
        Assert.Equal(3000, game.GetProvince(Province(0)).Growth);
    }

    [Fact]
    public void Occupied_provinces_do_not_grow_but_can_shrink()
    {
        var game = Start("RRB", [new(1933, 2000)], [new(1933, -500)]);
        var snapshot = game.CreateSnapshot();
        game = new GameSimulation(World("RRB", [new(1933, 2000)], [new(1933, -500)]), snapshot with
        {
            Owners = [new(Province(0), Red), new(Province(1), Red, Blue), new(Province(2), Blue, Red)],
            Wars = [new War(Blue, Red, GameTime.Start)],
        });

        Assert.Equal((2000, 0, -500), (Growth(0), Growth(1), Growth(2)));
        Assert.Equal(2000, game.GetCountry(Red).Economy.Growth);

        int Growth(int province) => game.GetProvince(Province(province)).Growth;
    }

    [Fact]
    public void Money_for_the_people_takes_time_and_brings_growth()
    {
        var game = Start("RB", [new(1933, 100)], []);
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetSpending(Red, 101, 0)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetSpending(Red, 0, -1)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetSpending(Red, 100, 0)));

        Run(game, 30 * Day);
        var early = game.GetCountry(Red).Economy.Social;
        Run(game, 2 * Year);
        var late = game.GetCountry(Red).Economy.Social;

        Assert.InRange(early.LevelPercent, 20, 35);
        Assert.Equal((100, 100), (late.Percent, late.LevelPercent));
        Assert.InRange(late.Effect, 295, 300);
        Assert.Equal(100 + late.Effect, game.GetProvince(Province(0)).Growth);
        Assert.Equal(0, game.GetCountry(Red).Economy.Science.Effect);
    }

    [Fact]
    public void Money_for_science_speeds_up_research()
    {
        var (with, without) = (Start("RB", [], []), Start("RB", [], []));
        with.Execute(new SetSpending(Red, 0, 50));

        Run(with, 2 * Year);
        Run(without, 2 * Year);

        Assert.InRange(with.GetCountry(Red).Economy.Science.Effect, 19, 20);
        Assert.InRange(with.GetResearch(Red).Output * 100 / without.GetResearch(Red).Output, 118, 120);
    }

    [Fact]
    public void Nobody_spends_more_than_the_treasury_holds()
    {
        var game = Start("RB", [], []);
        game.Execute(new SetSpending(Red, 100, 100));

        // Taxes pay for one half, and the treasury for the other one until it is empty.
        Run(game, 3 * Year);

        var economy = game.GetCountry(Red).Economy;
        Assert.Equal(0, economy.Money);
        Assert.Equal((economy.Budget.Taxes, 0), (economy.Budget.Social + economy.Budget.Science, economy.Budget.Balance));
        Assert.InRange(economy.Social.LevelPercent, 49, 51);
        Assert.InRange(economy.Science.LevelPercent, 49, 51);
    }

    [Fact]
    public void The_fallen_are_missing_at_home_and_not_in_the_colonies()
    {
        var world = World("RRB", [], []);
        world = world with { Provinces = [.. world.Provinces.Select((province, i) => province with { Region = i == 1 ? Colony : Home })] };
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with
        {
            Economies = [.. snapshot.Economies.Select(economy => economy.Country == Red ? economy with { Mourned = 3000 } : economy)],
        });

        Run(game, 31 * Day);

        Assert.Equal((97_000, 100_000, 100_000), (People(0), People(1), People(2)));
        Assert.Equal(0, game.CreateSnapshot().Economies.Single(economy => economy.Country == Red).Mourned);

        long People(int province) => game.GetProvince(Province(province)).Population;
    }

    [Fact]
    public void Replacements_are_counted_as_fallen()
    {
        var world = World("RB", [], [], (Foot, 0));
        world = world with { UnitTypes = [.. world.UnitTypes.Select(type => type with { Soldiers = 1000 })] };
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with { Divisions = [snapshot.Divisions[0] with { Strength = 5000 }] });

        // The first day of the month counts nothing yet, because everyone is still alive.
        Run(game, 29 * Day);

        Assert.InRange(game.CreateSnapshot().Economies.Single(economy => economy.Country == Red).Mourned, 480, 500);
        Assert.Equal(100_000, game.GetProvince(Province(0)).Population);
        Run(game, 3 * Day);
        Assert.InRange(game.GetProvince(Province(0)).Population, 99_490, 99_530);
    }

    [Fact]
    public void More_people_make_room_for_more_factories_and_fewer_do_not_take_it_away()
    {
        var world = World("RRB", [], [new(1933, -5000)]);
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with
        {
            Populations = [new(Province(0), 200_000_000), new(Province(1), 10_100_000_000), new(Province(2), 50_000_000)],
        });

        // Ten factories at the start give room for 22. Twice the people bring ten more, and so do ten million the first two.
        Assert.Equal(32, game.GetProvince(Province(0)).MaxIndustry);
        Assert.Equal(22 + 1000 + 2, game.GetProvince(Province(1)).MaxIndustry);
        Assert.Equal(22, game.GetProvince(Province(2)).MaxIndustry);

        // Factories that were built in better times stay, but there is no room for another one.
        var later = new GameSimulation(world, snapshot with { Factories = [new(Province(0), 30)] });
        Assert.Equal((30, 30), (later.GetProvince(Province(0)).Industry, later.GetProvince(Province(0)).MaxIndustry));
        Assert.False(later.CanBuildFactory(Province(0)));
    }

    [Fact]
    public void The_computer_spends_what_it_does_not_need()
    {
        var game = new GameSimulation(World("RB", [], []), Red);

        Run(game, 4 * Year);
        var rich = game.GetCountry(Blue).Economy;
        Run(game, 6 * Year);
        var later = game.GetCountry(Blue).Economy;

        Assert.True(rich.Social.Percent > 0 && rich.Science.Percent > 0);
        Assert.True(later.Money < game.GetCountry(Red).Economy.Money / 2);
        Assert.Equal(0, game.GetCountry(Red).Economy.Social.Percent);
    }

    [Fact]
    public void The_computer_saves_money_for_its_troops_in_a_war()
    {
        // Green between them keeps the armies apart.
        var game = new GameSimulation(World("RGB", [], []), Red);
        Run(game, 4 * Year);
        var before = game.GetCountry(Blue).Economy.Social.Percent;
        Assert.True(before > 20, $"{before} %");

        game.Execute(new DeclareWar(Red, Blue));
        Run(game, 60 * 24);

        Assert.True(game.IsAtWar(Red, Blue));
        Assert.Equal(before - 20, game.GetCountry(Blue).Economy.Social.Percent);
    }

    [Fact]
    public void Older_games_get_the_inhabitants_that_are_usual_by_then()
    {
        var world = World("RB", [new(1933, 2000)], [new(1933, 500)]);
        var game = new GameSimulation(world, Red);
        Run(game, (5 * Year) + 100);
        var snapshot = game.CreateSnapshot();

        var loaded = new GameSimulation(world, snapshot with { Populations = [], Economies = [] });

        Assert.Equal(snapshot.Populations[0], loaded.CreateSnapshot().Populations[0]);
    }

    [Fact]
    public void A_loaded_game_goes_on_like_the_running_one()
    {
        var world = World("RB", [new(1933, 2000), new(1950, 100)], [new(1933, 500)], (Foot, 0), (Foot, 1));
        var game = new GameSimulation(world, Red);
        game.Execute(new SetSpending(Red, 40, 30));
        Run(game, 500);
        var loaded = new GameSimulation(world, game.CreateSnapshot());

        Run(game, 2 * Year);
        Run(loaded, 2 * Year);

        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
    }

    [Fact]
    public void Damaged_games_are_rejected()
    {
        var world = World("RB", [], []);
        var good = new GameSimulation(world, Red).CreateSnapshot();
        var red = good.Economies.Single(economy => economy.Country == Red);

        Reject(good with { Populations = [good.Populations[0]] });
        Reject(good with { Populations = [good.Populations[0], good.Populations[1] with { Count = -1 }] });
        Reject(good with { Economies = [red with { Mourned = -1 }] });
        Reject(good with { Economies = [red with { Spending = new(101, 0, 0, 0) }] });
        Reject(good with { Economies = [red with { Spending = new(0, 0, 0, 100_001) }] });

        void Reject(GameSnapshot broken) => Assert.Throws<ArgumentException>(() => new GameSimulation(world, broken));
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);

    private static GameSimulation Start(string map, GrowthRate[] red, GrowthRate[] others) => new(World(map, red, others), Red);

    /// <summary>Red provinces are at home, all others are colonies. Every province has ten factories.</summary>
    private static WorldData World(string map, GrowthRate[] red, GrowthRate[] others, params (UnitTypeId Type, int Province)[] divisions)
    {
        var world = Create(map, divisions, _ => 10);
        return world with
        {
            Provinces = [.. world.Provinces.Select((province, i) => province with { Region = map[i] == 'R' ? Home : Colony })],
            PopulationRegions = [new(Colony, "Kolonie", others), new(Home, "Heimat", red)],
        };
    }
}

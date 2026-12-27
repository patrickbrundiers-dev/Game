using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public class EconomyTests
{
    private static readonly GoodId Ore = new("good.ore");
    private static readonly GoodId Fuel = new("good.fuel");
    private static readonly GoodId Steel = new("good.steel");
    private static readonly Func<int, int> TenFactories = _ => 10;

    [Fact]
    public void Industry_builds_divisions_in_the_capital()
    {
        // Half of 20 factories needs 10 days for 100 factory days.
        var game = Start("RR", []);
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, Foot)));

        Run(game, 9 * 24);
        Assert.Equal(new ProductionItem(Foot, 90_000), Assert.Single(game.GetCountry(Red).Economy.Queue));

        Run(game, 24);
        var division = Assert.Single(game.Divisions);
        Assert.Equal(("101. Fußdivision", Province(0)), (division.Name, division.Location));
        Assert.Empty(game.GetCountry(Red).Economy.Queue);
        Assert.Equal([new DivisionFormed(new GameTime((9 * 24) + 1), division.Id, Province(0))], game.TakeEvents());
    }

    [Fact]
    public void Queue_is_limited_and_entries_can_be_removed()
    {
        var game = Start("RR", []);
        Assert.Equal(CommandResult.UnknownUnitType, game.Execute(new ProduceDivision(Red, new("unit.x"))));
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, i == 3 ? Tank : Foot)));
        }

        Assert.Equal(CommandResult.QueueFull, game.Execute(new ProduceDivision(Red, Foot)));
        Assert.Equal(CommandResult.NotInQueue, game.Execute(new CancelProduction(Red, 20)));
        Assert.Equal(CommandResult.NotInQueue, game.Execute(new CancelProduction(Red, -1)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new CancelProduction(Red, 3)));
        Assert.Equal(19, game.GetCountry(Red).Economy.Queue.Count);
        Assert.All(game.GetCountry(Red).Economy.Queue, item => Assert.Equal(Foot, item.Type));
    }

    [Fact]
    public void Upkeep_reduces_what_is_left_for_production()
    {
        var game = Start("RR", [.. Enumerable.Repeat((Tank, 0), 100)]);
        game.Execute(new ProduceDivision(Red, Foot));

        Run(game, 1);

        // Each of the 100 tank divisions costs 300 / 6000 of a factory.
        var economy = game.GetCountry(Red).Economy;
        Assert.Equal((20, 10_000L, 5_000L), (economy.Industry, economy.DailyOutput, economy.DailyUpkeep));
        Assert.Equal(5_000, economy.Queue[0].Progress);
    }

    [Fact]
    public void Occupied_provinces_produce_less()
    {
        var data = World("RRB", []);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with { Owners = [.. start.Owners.Select(owner => owner with { Controller = Red })] });

        var economy = game.GetCountry(Red).Economy;
        Assert.Equal((30, 12_000L, 200L), (economy.Industry, economy.DailyOutput, economy.Population));
        Assert.Equal(0, game.GetCountry(Blue).Economy.Industry);
    }

    [Fact]
    public void Losses_are_replaced_up_to_a_daily_limit()
    {
        var data = World("RR", [(Foot, 0)]);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with { Divisions = [start.Divisions[0] with { Strength = 5000, Organisation = 0 }] });

        Run(game, 25);

        var division = Assert.Single(game.Divisions);
        Assert.Equal((5600, 1000), (division.Strength, division.Organisation));
    }

    [Fact]
    public void Idle_factories_earn_money_for_the_treasury()
    {
        var game = Start("RR", []);
        var before = game.GetCountry(Red).Economy.Money;

        Run(game, 1);
        Assert.Equal(20_000, game.GetCountry(Red).Economy.Budget.Taxes);
        Assert.Equal(before + 20_000, game.GetCountry(Red).Economy.Money);

        // As soon as the state has work, only the other half pays taxes.
        game.Execute(new ProduceDivision(Red, Foot));
        Run(game, 24);
        Assert.Equal(10_000, game.GetCountry(Red).Economy.Budget.Taxes);
    }

    [Fact]
    public void Economy_can_be_changed_after_a_while_and_war_economy_ends_with_the_war()
    {
        var game = Start("RB", []);
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetEconomyMode(Red, EconomyMode.Rearmament)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetEconomyMode(Red, (EconomyMode)7)));
        Assert.Equal(CommandResult.NotAtWar, game.Execute(new SetEconomyMode(Red, EconomyMode.War)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetEconomyMode(Red, EconomyMode.Peace)));
        Assert.Equal(2_500, game.GetCountry(Red).Economy.DailyOutput);
        Assert.Equal(new GameTime(90 * 24), game.GetCountry(Red).Economy.NextModeChange);
        Assert.Equal(CommandResult.ChangedRecently, game.Execute(new SetEconomyMode(Red, EconomyMode.Rearmament)));

        // In a war nobody has to wait.
        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetEconomyMode(Red, EconomyMode.War)));
        Assert.Equal(8_000, game.GetCountry(Red).Economy.DailyOutput);

        var peace = new GameSimulation(World("RB", []), game.CreateSnapshot() with { Wars = [] });
        Run(peace, 1);
        Assert.Equal(EconomyMode.Rearmament, peace.GetCountry(Red).Economy.Mode);
        Assert.Contains(new WarEconomyEnded(new GameTime(1), Red), peace.TakeEvents());

        Run(peace, 90 * 24);
        Assert.Equal(CommandResult.Accepted, peace.Execute(new SetEconomyMode(Red, EconomyMode.Peace)));
    }

    [Fact]
    public void Factories_are_built_only_at_home_and_as_long_as_there_is_room()
    {
        var game = Start("RRB", [], i => i == 1 ? 0 : 10);
        Assert.Equal(CommandResult.UnknownProvince, game.Execute(new BuildFactory(Red, new("province.x"))));
        Assert.Equal(CommandResult.NotYourProvince, game.Execute(new BuildFactory(Red, Province(2))));
        Assert.Equal(CommandResult.Accepted, game.Execute(new BuildFactory(Red, Province(1))));
        Assert.Equal(CommandResult.Accepted, game.Execute(new BuildFactory(Red, Province(1))));
        Assert.Equal(CommandResult.NoRoom, game.Execute(new BuildFactory(Red, Province(1))));
        Assert.Equal(CommandResult.Accepted, game.Execute(new CancelConstruction(Red, 1)));
        Assert.Equal(CommandResult.NotInQueue, game.Execute(new CancelConstruction(Red, 1)));

        // 50 days of work for 5 factories.
        Run(game, 9 * 24);
        Assert.Equal(0, game.World.GetIndustry(Province(1)));
        Run(game, 24);
        Assert.Equal(1, game.World.GetIndustry(Province(1)));
        Assert.Equal(11, game.GetCountry(Red).Economy.Industry);
        Assert.Equal([new FactoryBuilt(new GameTime((9 * 24) + 1), Province(1), Red)], game.TakeEvents());
        Assert.Equal([new ProvinceFactories(Province(1), 1)], game.CreateSnapshot().Factories);
    }

    [Fact]
    public void Share_of_construction_divides_the_work()
    {
        var game = Start("RR", []);
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetConstructionShare(Red, 101)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetConstructionShare(Red, 30)));
        game.Execute(new ProduceDivision(Red, Foot));
        game.Execute(new BuildFactory(Red, Province(0)));

        Run(game, 1);

        var economy = game.GetCountry(Red).Economy;
        Assert.Equal((7_000L, 3_000L), (economy.Queue[0].Progress, economy.Construction[0].Progress));
    }

    [Fact]
    public void Missing_goods_are_made_from_raw_materials()
    {
        // 10 days of work: 100 for the division itself and 100 steel with half a day each, which take 200 ore.
        var game = StartWithGoods("RR", [], (0, Ore, 1000));
        game.Execute(new ProduceDivision(Red, Foot));

        Run(game, 24);

        var economy = game.GetCountry(Red).Economy;
        Assert.Equal(100_000L * 10 / 150, economy.Queue[0].Progress, 1.0);
        Assert.Null(economy.Shortage);
        var ore = economy.Goods.Single(good => good.Definition.Id == Ore);
        Assert.True(ore.Usage > 0);
        Assert.Equal(1_000_000, ore.Extraction);
    }

    [Fact]
    public void Without_raw_materials_the_factories_stand_still()
    {
        // The stores of the start hold 10 ore for each of the 20 factories, exactly enough for one division.
        var game = StartWithGoods("RR", []);
        game.Execute(new ProduceDivision(Red, Foot));
        game.Execute(new ProduceDivision(Red, Foot));

        Run(game, 30 * 24);

        var economy = game.GetCountry(Red).Economy;
        Assert.Single(game.Divisions);
        Assert.Equal((Ore, 0L), (economy.Shortage, Assert.Single(economy.Queue).Progress));
        Assert.True(economy.Goods.Single(good => good.Definition.Id == Ore).Usage > 0);
    }

    [Fact]
    public void Shortages_are_covered_by_imports_from_neighbours()
    {
        var game = StartWithGoods("RB", [], (1, Ore, 100));
        game.Execute(new ProduceDivision(Red, Foot));

        Run(game, 40 * 24);

        Assert.Single(game.Divisions);
        var blue = game.CreateSnapshot().Economies.Single(economy => economy.Country == Blue);
        Assert.True(blue.Money > 0);
    }

    [Fact]
    public void Imports_cost_money_and_can_be_forbidden()
    {
        var game = StartWithGoods("RB", [], (1, Ore, 100));
        Assert.Equal(CommandResult.UnknownGood, game.Execute(new SetTrade(Red, new("good.x"), true, true)));
        Assert.Equal(CommandResult.UnknownGood, game.Execute(new SetTrade(Red, Steel, true, true)));
        for (var i = 0; i < 5; i++)
        {
            game.Execute(new ProduceDivision(Red, Foot));
        }

        Run(game, 20 * 24);
        var trading = game.GetCountry(Red).Economy;
        var bought = trading.Goods.Single(good => good.Definition.Id == Ore).Trade;
        Assert.True(bought > 0);
        Assert.Equal(bought * 2, trading.Budget.Imports);
        Assert.Equal(bought * 2, game.GetCountry(Blue).Economy.Budget.Exports);
        Assert.Equal(-bought, game.GetCountry(Blue).Economy.Goods.Single(good => good.Definition.Id == Ore).Trade);

        Assert.Equal(CommandResult.Accepted, game.Execute(new SetTrade(Red, Ore, false, true)));
        Run(game, 24);
        Assert.Equal(0, game.GetCountry(Red).Economy.Budget.Imports);
    }

    [Fact]
    public void Enemies_do_not_trade_and_the_stronger_fleet_blocks_the_sea()
    {
        // Red needs ore, Green has it, and Blue lies in between. The way over sea leads through a zone without harbours.
        const string Map = "RBG";
        (char, int)[] weak = [('R', 1), ('B', 1), ('B', 1)];
        (char, int)[] strong = [('R', 0), ('R', 0), ('R', 1), ('R', 1), ('R', 1), ('R', 2), ('R', 2), ('B', 1)];
        Assert.True(Imports(weak, isWar: false) > 0);
        Assert.True(Imports(strong, isWar: true) > 0);
        Assert.Equal(0, Imports(weak, isWar: true));

        long Imports((char, int)[] ships, bool isWar)
        {
            var world = WithGoods(World(Map, [], i => Map[i] == 'R' ? 10 : 0), (2, Ore, 100)).WithSeas([[0], [], [2]], ships);
            var game = new GameSimulation(world, Red);
            if (isWar)
            {
                game.Execute(new DeclareWar(Red, Blue));
            }

            for (var i = 0; i < 5; i++)
            {
                game.Execute(new ProduceDivision(Red, Foot));
            }

            Run(game, 20 * 24);
            return game.GetCountry(Red).Economy.Budget.Imports;
        }
    }

    [Fact]
    public void Tanks_without_fuel_are_reported()
    {
        // 200 units in store last for two days.
        var game = StartWithGoods("RR", [.. Enumerable.Repeat((Tank, 0), 100)]);
        Run(game, 25);
        Assert.False(game.GetCountry(Red).Economy.LacksFuel);
        Run(game, 24);
        Assert.True(game.GetCountry(Red).Economy.LacksFuel);
    }

    [Fact]
    public void Conquered_provinces_produce_less_than_those_at_home_even_after_the_surrender()
    {
        var data = World("RRB", []);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with { Owners = [.. start.Owners.Select(owner => owner with { Country = Red, Controller = Red })] });

        var economy = game.GetCountry(Red).Economy;
        Assert.Equal((30, 13_000L), (economy.Industry, economy.DailyOutput));
    }

    [Fact]
    public void The_computer_raises_nothing_that_needs_fuel_without_any()
    {
        var world = WithGoods(World("RB", [.. Enumerable.Repeat((Tank, 1), 40)]), (1, Ore, 30));
        var game = new GameSimulation(world, Red);
        Run(game, 7 * 24);
        Assert.True(game.GetCountry(Blue).Economy.LacksFuel);
        var snapshot = game.CreateSnapshot();
        var blue = snapshot.Economies.Single(economy => economy.Country == Blue);
        var stuck = blue with { Queue = [new(Tank, 5), new(Foot, 0)] };
        var loaded = new GameSimulation(
            world, snapshot with { Economies = [.. snapshot.Economies.Select(economy => economy.Country == Blue ? stuck : economy)] });

        loaded.Execute(new DeclareWar(Red, Blue));
        Run(loaded, 3 * 24);

        Assert.True(loaded.GetCountry(Blue).Economy.LacksFuel);
        Assert.DoesNotContain(loaded.GetCountry(Blue).Economy.Queue, item => item.Type == Tank);
        Assert.Equal(40, loaded.Divisions.Count(division => division.Type.Id == Tank));
    }

    [Fact]
    public void Soldiers_are_paid_before_goods_are_bought_and_money_is_spent()
    {
        // Red has no ore and hardly any money. Its soldiers cost more than half of what it earns.
        var world = WithGoods(World("RB", [(Foot, 0)]), (1, Ore, 100));
        world = world with { UnitTypes = [.. world.UnitTypes.Select(type => type with { Soldiers = 2000 })] };
        var game = new GameSimulation(world, Red);
        game.Execute(new ProduceDivision(Red, Foot));
        game.Execute(new SetSpending(Red, 100, 100));
        Run(game, 24);
        var snapshot = game.CreateSnapshot();
        var due = game.GetCountry(Red).Economy.Budget.Pay;
        Assert.True(due > 0);
        var poor = new GameSimulation(
            world, snapshot with { Economies = [.. snapshot.Economies.Select(economy => economy.Country == Red ? economy with { Money = due } : economy)] });

        for (var day = 0; day < 60; day++)
        {
            Run(poor, 24);
            Assert.Equal(due, poor.GetCountry(Red).Economy.Budget.Pay);
        }
    }

    [Fact]
    public void Nobody_joins_when_the_population_is_exhausted()
    {
        // 200,000 inhabitants give 6,000 soldiers.
        var world = World("RR", [(Foot, 0)]);
        var game = new GameSimulation(world with { UnitTypes = [.. world.UnitTypes.Select(type => type with { Soldiers = 4000 })] }, Red);
        Assert.Equal(2000, game.GetCountry(Red).Economy.Recruits);
        game.Execute(new ProduceDivision(Red, Foot));

        Run(game, 30 * 24);

        Assert.Equal(0, Assert.Single(game.GetCountry(Red).Economy.Queue).Progress);
        Assert.True(game.GetCountry(Red).Economy.Budget.Pay > 0);
    }

    [Fact]
    public void Economy_continues_exactly_after_saving()
    {
        var world = WithGoods(World("RRBG", [(Foot, 0), (Tank, 1), (Foot, 2)]), (2, Ore, 30), (3, Fuel, 5));
        var game = new GameSimulation(world, Red);
        game.Execute(new ProduceDivision(Red, Foot));
        game.Execute(new ProduceDivision(Red, Tank));
        game.Execute(new BuildFactory(Red, Province(1)));
        game.Execute(new SetTrade(Red, Fuel, true, false));
        Run(game, (15 * 24) + 7);
        var loaded = new GameSimulation(world, game.CreateSnapshot());
        game.TakeEvents();

        Run(game, 60 * 24);
        Run(loaded, 60 * 24);

        Assert.Equivalent(game.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
        Assert.Equal(game.TakeEvents(), loaded.TakeEvents());
    }

    [Fact]
    public void The_computer_builds_factories_in_peace()
    {
        var game = Start("RB", []);

        Run(game, 60 * 24);

        Assert.True(game.GetCountry(Blue).Economy.Industry > 10);
    }

    private static WorldData World(string map, (UnitTypeId Type, int Province)[] divisions, Func<int, int>? industry = null)
    {
        var world = Create(map, divisions, industry ?? TenFactories);
        return world with { Countries = [.. world.Countries.Select(country => country with { Economy = EconomyMode.Rearmament })] };
    }

    /// <summary>Foot soldiers need 100 steel, one steel needs 2 ore, and a tank division burns 1 fuel per day.</summary>
    private static WorldData WithGoods(WorldData world, params (int Province, GoodId Good, int Amount)[] deposits) => world with
    {
        Goods = [new(Ore, "Erz", 2, 0, []), new(Fuel, "Treibstoff", 4, 0, []), new(Steel, "Stahl", 0, 500, [new(Ore, 2)])],
        UnitTypes =
        [
            world.UnitTypes[0] with { Equipment = [new(Steel, 100)] },
            world.UnitTypes[1] with { DailyNeeds = [new(Fuel, 1)] },
        ],
        Provinces = [.. world.Provinces.Select((province, i) => province with
        {
            Deposits = [.. deposits.Where(deposit => deposit.Province == i).Select(deposit => new GoodAmount(deposit.Good, deposit.Amount))],
        })],
    };

    private static GameSimulation Start(string map, (UnitTypeId Type, int Province)[] divisions, Func<int, int>? industry = null) =>
        new(World(map, divisions, industry), Red);

    private static GameSimulation StartWithGoods(
        string map, (UnitTypeId Type, int Province)[] divisions, params (int Province, GoodId Good, int Amount)[] deposits) =>
        new(WithGoods(World(map, divisions), deposits), Red);

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

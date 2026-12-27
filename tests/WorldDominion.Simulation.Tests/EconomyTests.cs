using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public class EconomyTests
{
    private static readonly Func<int, int> TenFactories = _ => 10;

    [Fact]
    public void Industry_builds_divisions_in_the_capital()
    {
        // 20 factories need 5 days for 100 factory days.
        var game = new GameSimulation(Create("RR", [], TenFactories), Red);
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, Foot)));

        Run(game, 4 * 24);
        Assert.Equal(new ProductionItem(Foot, 80_000), Assert.Single(game.GetCountry(Red).Economy.Queue));

        Run(game, 24);
        var division = Assert.Single(game.Divisions);
        Assert.Equal(("101. Fußdivision", Province(0)), (division.Name, division.Location));
        Assert.Empty(game.GetCountry(Red).Economy.Queue);
        Assert.Equal([new DivisionFormed(new GameTime((4 * 24) + 1), division.Id, Province(0))], game.TakeEvents());
    }

    [Fact]
    public void Queue_is_limited_and_entries_can_be_removed()
    {
        var game = new GameSimulation(Create("RR", [], TenFactories), Red);
        Assert.Equal(CommandResult.UnknownUnitType, game.Execute(new ProduceDivision(Red, new("unit.x"))));
        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, i == 3 ? Tank : Foot)));
        }

        Assert.Equal(CommandResult.QueueFull, game.Execute(new ProduceDivision(Red, Foot)));
        Assert.Equal(CommandResult.NotInQueue, game.Execute(new CancelProduction(Red, 20)));
        Assert.Equal(CommandResult.NotInQueue, game.Execute(new CancelProduction(Blue, 0)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new CancelProduction(Red, 3)));
        Assert.Equal(19, game.GetCountry(Red).Economy.Queue.Count);
        Assert.All(game.GetCountry(Red).Economy.Queue, item => Assert.Equal(Foot, item.Type));
    }

    [Fact]
    public void Upkeep_reduces_what_is_left_for_production()
    {
        var game = new GameSimulation(Create("RR", [.. Enumerable.Repeat((Tank, 0), 100)], TenFactories), Red);
        game.Execute(new ProduceDivision(Red, Foot));

        Run(game, 1);

        // Each of the 100 tank divisions costs 300 / 6000 of a factory.
        var economy = game.GetCountry(Red).Economy;
        Assert.Equal((20, 20_000L, 5_000L), (economy.Industry, economy.DailyOutput, economy.DailyUpkeep));
        Assert.Equal(15_000, economy.Queue[0].Progress);
    }

    [Fact]
    public void Occupied_provinces_produce_less()
    {
        var data = Create("RRB", [], TenFactories);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with { Owners = [.. start.Owners.Select(owner => owner with { Controller = Red })] });

        Assert.Equal((30, 24_000L), (game.GetCountry(Red).Economy.Industry, game.GetCountry(Red).Economy.DailyOutput));
        Assert.Equal(0, game.GetCountry(Blue).Economy.Industry);
    }

    [Fact]
    public void Losses_are_replaced_up_to_a_daily_limit()
    {
        var data = Create("RR", [(Foot, 0)], TenFactories);
        var start = new GameSimulation(data, Red).CreateSnapshot();
        var game = new GameSimulation(data, start with { Divisions = [start.Divisions[0] with { Strength = 5000, Organisation = 0 }] });

        Run(game, 25);

        var division = Assert.Single(game.Divisions);
        Assert.Equal((5600, 1000), (division.Strength, division.Organisation));
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

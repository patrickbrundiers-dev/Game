using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Simulation.Tests;

public class GameSimulationTests
{
    private static readonly DivisionId Foot = new(1);
    private static readonly DivisionId Tank = new(2);
    private static readonly DivisionId Blue = new(3);

    private readonly GameSimulation _game = new(TestWorld.Create(), TestWorld.Red);

    [Fact]
    public void Division_arrives_after_the_marching_time()
    {
        // 222 km at 240 km a day are 22.2 hours, rounded up.
        Assert.Equal(CommandResult.Accepted, Move(Tank, TestWorld.B));
        Assert.Equal((23, 23, 23), (Get(Tank).StageHours, Get(Tank).StageHoursLeft, Get(Tank).HoursToTarget));

        Advance(22);
        Assert.Equal(TestWorld.A, Get(Tank).Location);
        Assert.Empty(_game.TakeEvents());

        Advance(1);
        Assert.Equal(TestWorld.B, Get(Tank).Location);
        Assert.Empty(Get(Tank).Path);
        Assert.Equal([new DivisionArrived(new GameTime(23), Tank, TestWorld.B)], _game.TakeEvents());
        Assert.Empty(_game.TakeEvents());
    }

    [Fact]
    public void Slower_divisions_need_longer()
    {
        Move(Foot, TestWorld.B);

        Advance(221);
        Assert.Equal(TestWorld.A, Get(Foot).Location);
        Advance(1);
        Assert.Equal(TestWorld.B, Get(Foot).Location);
    }

    [Fact]
    public void Repeating_an_order_does_not_restart_the_march()
    {
        Move(Tank, TestWorld.B);
        Advance(10);

        Move(Tank, TestWorld.B);

        Assert.Equal(13, Get(Tank).StageHoursLeft);
    }

    [Fact]
    public void Stopped_divisions_stay_where_they_are()
    {
        Move(Tank, TestWorld.B);
        Advance(10);

        Assert.Equal(CommandResult.Accepted, _game.Execute(new StopDivision(TestWorld.Red, Tank)));

        Advance(100);
        Assert.Equal(TestWorld.A, Get(Tank).Location);
        Assert.Empty(_game.TakeEvents());
    }

    [Fact]
    public void Orders_that_cannot_be_carried_out_are_rejected_without_effect()
    {
        Assert.Equal(CommandResult.NotYourDivision, Move(Blue, TestWorld.B));
        Assert.Equal(CommandResult.NotYourDivision, Move(new DivisionId(99), TestWorld.B));
        Assert.Equal(CommandResult.NotYourDivision, _game.Execute(new StopDivision(TestWorld.Red, Blue)));
        Assert.Equal(CommandResult.UnknownProvince, Move(Tank, new ProvinceId("province.x")));
        Assert.Equal(CommandResult.NoAccess, Move(Tank, TestWorld.C));
        Assert.Equal(CommandResult.NoPath, _game.Execute(new MoveDivision(TestWorld.Blue, Blue, TestWorld.D)));

        Assert.All(_game.Divisions, division => Assert.Empty(division.Path));
    }

    [Fact]
    public void Same_commands_give_the_same_game_even_after_saving()
    {
        var other = new GameSimulation(TestWorld.Create(), TestWorld.Red);
        foreach (var hours in new[] { 5, 30, 200 })
        {
            Move(Tank, TestWorld.B);
            other.Execute(new MoveDivision(TestWorld.Red, Tank, TestWorld.B));
            Move(Foot, TestWorld.B);
            other.Execute(new MoveDivision(TestWorld.Red, Foot, TestWorld.B));
            Advance(hours);
            other.Advance(hours, TestContext.Current.CancellationToken);

            // The other game is saved and loaded in the middle of the march.
            other = new GameSimulation(TestWorld.Create(), other.CreateSnapshot());
        }

        Assert.Equivalent(_game.CreateSnapshot(), other.CreateSnapshot(), strict: true);
        Assert.Equal(TestWorld.B, Get(Foot).Location);
    }

    [Fact]
    public void Saved_games_that_contradict_the_scenario_or_themselves_are_rejected()
    {
        Move(Tank, TestWorld.B);
        var good = _game.CreateSnapshot();
        var tank = good.Divisions[1];
        GameSnapshot[] broken =
        [
            good with { ScenarioId = "scenario.other" },
            good with { Player = new("country.x") },
            good with { Owners = [.. good.Owners.Skip(1)] },
            good with { NextDivision = new(2) },
            good with { Divisions = [tank, tank] },
            good with { Divisions = [tank with { Type = new("unit.x") }] },
            good with { Divisions = [tank with { Owner = new("country.x") }] },
            good with { Divisions = [tank with { Location = new("province.x") }] },
            good with { Divisions = [tank with { Path = [TestWorld.D] }] },
            good with { Divisions = [tank with { StageHoursLeft = 0 }] },
            good with { Divisions = [tank with { StageHoursLeft = 40 }] },
            good with { Divisions = [tank with { Path = [] }] },
            good with { Divisions = [tank with { Strength = 0 }] },
            good with { Divisions = [tank with { Organisation = 10_001 }] },
            good with { Divisions = [tank with { ArmyGroup = new(1) }] },
            good with { Wars = [new(TestWorld.Red, TestWorld.Blue, GameTime.Start)] },
            good with { Wars = [new(TestWorld.Blue, new("country.x"), GameTime.Start)] },
            good with { Wars = [new(TestWorld.Blue, TestWorld.Red, GameTime.End)] },
            good with { Wars = [new(TestWorld.Blue, TestWorld.Red, GameTime.Start)] },
            good with { Treaties = [new(TreatyKind.Alliance, TestWorld.Red, TestWorld.Blue, null)] },
            good with { Treaties = [new(TreatyKind.Guarantee, TestWorld.Red, TestWorld.Red, null)] },
            good with { Treaties = [good.Treaties[0], good.Treaties[0]] },
            good with { Offers = [new(OfferKind.Alliance, TestWorld.Red, new("country.x"), GameTime.End, null)] },
            good with { ArmyGroups = [new(new(1), TestWorld.Red, 1, ArmyGroupOrder.None, null)] },
            good with { NextArmyGroup = new(2), ArmyGroups = [new(new(1), TestWorld.Red, 1, ArmyGroupOrder.Hold, null)] },
            good with { Economies = [good.Economies[0], good.Economies[0]] },
            WithEconomy(economy => economy with { Country = new("country.x") }),
            WithEconomy(economy => economy with { Queue = [new(new("unit.x"), 0)] }),
            WithEconomy(economy => economy with { Queue = [new(TestWorld.Foot, 30_001)] }),
            WithEconomy(economy => economy with { Construction = [new(new("province.x"), 0)] }),
            WithEconomy(economy => economy with { Construction = [new(TestWorld.A, -1)] }),
            WithEconomy(economy => economy with { ConstructionPercent = 101 }),
            WithEconomy(economy => economy with { Money = -1 }),
            WithEconomy(economy => economy with { Goods = [new(new("good.x"), 0, 0)] }),
            WithEconomy(economy => economy with { Goods = [new(TestWorld.Iron, -1, 0)] }),
            good with { Factories = [new(new("province.x"), 1)] },
            good with { Factories = [new(TestWorld.A, -1)] },
        ];

        Assert.All(broken, snapshot =>
            Assert.Throws<ArgumentException>(() => new GameSimulation(TestWorld.Create(), snapshot)));
        Assert.Equivalent(good, new GameSimulation(TestWorld.Create(), good).CreateSnapshot(), strict: true);

        GameSnapshot WithEconomy(Func<EconomySnapshot, EconomySnapshot> change) => good with { Economies = [change(good.Economies[1])] };
    }

    [Fact]
    public void March_ends_when_the_next_province_is_closed()
    {
        Move(Tank, TestWorld.B);
        var saved = _game.CreateSnapshot();
        var game = new GameSimulation(TestWorld.Create(), saved with
        {
            Owners = [.. saved.Owners.Select(owner => owner.Province == TestWorld.B ? new(owner.Province, TestWorld.Blue) : owner)],
        });

        game.Advance(50, TestContext.Current.CancellationToken);

        Assert.Equal([new DivisionHalted(new GameTime(23), Tank, TestWorld.A)], game.TakeEvents());
        Assert.Empty(game.Divisions.Single(division => division.Id == Tank).Path);
    }

    private CommandResult Move(DivisionId division, ProvinceId target) =>
        _game.Execute(new MoveDivision(TestWorld.Red, division, target));

    private DivisionInfo Get(DivisionId id) => _game.Divisions.Single(division => division.Id == id);

    private void Advance(int hours) => _game.Advance(hours, TestContext.Current.CancellationToken);
}

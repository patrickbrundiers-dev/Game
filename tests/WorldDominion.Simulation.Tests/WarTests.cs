using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>War, combat, occupation and surrender. The player leads Red, so only orders of the test move red divisions.</summary>
public class WarTests
{
    [Fact]
    public void Troops_may_enter_another_country_only_in_war()
    {
        var game = Start("RRBB", (Foot, 1));

        Assert.Equal(CommandResult.NoAccess, Attack(game, 1, 2));
        Assert.Equal(CommandResult.Accepted, game.Execute(new DeclareWar(Red, Blue)));
        Assert.Equal(CommandResult.AlreadyAtWar, game.Execute(new DeclareWar(Blue, Red)));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new DeclareWar(Red, Red)));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new DeclareWar(Red, new("country.x"))));
        Assert.Equal(CommandResult.Accepted, Attack(game, 1, 2));
        Assert.Equal([Blue], game.GetCountry(Red).Enemies);
    }

    [Fact]
    public void An_undefended_province_is_taken_on_arrival()
    {
        var game = Start("RRBBBB", (Tank, 1));
        game.Execute(new DeclareWar(Red, Blue));
        Attack(game, 1, 2);

        Run(game, 24);

        Assert.Equal(Red, game.World.GetController(Province(2)));
        Assert.Equal(Blue, game.World.GetOwner(Province(2)));
        Assert.Contains(new ProvinceCaptured(new GameTime(12), Province(2), Red, Blue), game.TakeEvents());
    }

    [Fact]
    public void Superior_attackers_drive_the_defender_back()
    {
        var game = Start("RRBBBB", (Foot, 1), (Foot, 1), (Foot, 1), (Foot, 2));
        game.Execute(new DeclareWar(Red, Blue));
        for (var division = 1; division <= 3; division++)
        {
            Attack(game, division, 2);
        }

        Run(game, 1);
        var battle = Assert.Single(game.Battles);
        Assert.Equal((Province(2), Red, Blue, 3, 1), (battle.Place, battle.Attacker, battle.Defender, battle.AttackerCount, battle.DefenderCount));
        Assert.All(game.Divisions, division => Assert.True(division.IsFighting));

        Run(game, 330);
        var events = game.TakeEvents();
        Assert.Contains(events, happened => happened is DivisionRetreated { Division.Value: 4 });
        Assert.Contains(events, happened => happened is ProvinceCaptured { Province.Value: "province.p2" });
        Assert.Equal(Province(2), Get(game, 1).Location);
        Assert.InRange(Get(game, 1).Strength, 1, DivisionCondition.Full - 1);
    }

    [Fact]
    public void An_attack_without_superiority_fails()
    {
        var game = Start("RRBBBB", (Foot, 1), (Foot, 2));
        game.Execute(new DeclareWar(Red, Blue));
        Attack(game, 1, 2);

        Run(game, 170);

        Assert.Contains(game.TakeEvents(), happened => happened is AttackFailed { Division.Value: 1 });
        Assert.Equal(Province(1), Get(game, 1).Location);
        Assert.Empty(Get(game, 1).Path);
        Assert.Equal(Blue, game.World.GetController(Province(2)));
    }

    [Fact]
    public void Retreating_divisions_take_no_orders()
    {
        var game = Start("RRBBBB", (Tank, 1), (Tank, 1), (Foot, 2));
        game.Execute(new DeclareWar(Red, Blue));
        Attack(game, 1, 2);
        Attack(game, 2, 2);
        while (!Get(game, 3).IsRetreating)
        {
            Run(game, 1);
        }

        Assert.Equal(CommandResult.Retreating, game.Execute(new StopDivision(Blue, new(3))));
        Assert.Equal(CommandResult.Retreating, game.Execute(new MoveDivision(Blue, new(3), Province(3))));
        Run(game, 120);
        Assert.Equal(Province(3), Get(game, 3).Location);
    }

    [Fact]
    public void Beaten_divisions_without_a_way_out_are_destroyed()
    {
        // Red holds the province behind the defender.
        var game = Start("RRBRBBBB", (Tank, 1), (Tank, 1), (Tank, 3), (Foot, 2));
        game.Execute(new DeclareWar(Red, Blue));
        for (var division = 1; division <= 3; division++)
        {
            Attack(game, division, 2);
        }

        Run(game, 100);

        Assert.Contains(game.TakeEvents(), happened => happened is DivisionDestroyed { Place.Value: "province.p2" });
        Assert.DoesNotContain(game.Divisions, division => division.Id == new DivisionId(4));
    }

    [Fact]
    public void A_country_gives_up_when_too_much_is_lost()
    {
        var game = Start("RRBBB", (Tank, 1), (Foot, 4));
        game.Execute(new ProduceDivision(Blue, Foot));
        game.Execute(new DeclareWar(Red, Blue));
        Attack(game, 1, 2);
        Run(game, 12);

        // The capital and a third of the country: 30 + 70 / 3 of the 60 that it bears.
        Assert.Equal(88, game.GetCountry(Blue).SurrenderPercent);

        Attack(game, 1, 3);
        Run(game, 12);

        Assert.Contains(new CountrySurrendered(new GameTime(24), Blue, Red), game.TakeEvents());
        Assert.All(game.World.Provinces, province => Assert.Equal(Red, game.World.GetOwner(province.Id)));
        Assert.All(game.World.Provinces, province => Assert.Equal(Red, game.World.GetController(province.Id)));
        Assert.All(game.Divisions, division => Assert.Equal(Red, division.Owner));
        Assert.False(game.IsAtWar(Red, Blue));
        Assert.DoesNotContain(game.CreateSnapshot().ArmyGroups, group => group.Owner == Blue);
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new DeclareWar(Red, Blue)));
    }

    [Fact]
    public void Liberated_provinces_return_to_their_owner_and_foreign_troops_go_home()
    {
        // Blue occupies the green province 3. Red takes it from Blue and then defeats Blue.
        var start = new GameSimulation(Create("RRBGG", [(Tank, 1), (Tank, 1)]), Red).CreateSnapshot();
        var game = new GameSimulation(Create("RRBGG", [(Tank, 1), (Tank, 1)]), start with
        {
            Owners = [.. start.Owners.Select(owner => owner.Province == Province(3) ? owner with { Controller = Blue } : owner)],
            Wars = [new(Blue, Green, GameTime.Start), new(Blue, Red, GameTime.Start)],
        });
        var world = game.World;

        Attack(game, 1, 2);
        Run(game, 24);

        Assert.Equal(Red, world.GetOwner(Province(2)));
        Assert.Equal((Green, Green), (world.GetOwner(Province(3)), world.GetController(Province(3))));
        Assert.Contains(game.TakeEvents(), happened => happened is CountrySurrendered { Country.Value: "country.b" });
        Assert.All(game.Divisions, division => Assert.Equal(Red, world.GetController(division.Location.Province!.Value)));
        Assert.Empty(game.CreateSnapshot().Wars);
    }

    [Fact]
    public void Divisions_cut_off_from_supplies_wear_down_and_vanish()
    {
        // Province 3 is red, but blue land without a coast in between is all around it. Nothing supplies it.
        var data = Create("RBRBBB", [(Foot, 2)]);
        var landlocked = data with
        {
            Provinces = [.. data.Provinces, new(new("province.north"), "Nord", 1, 0, 0, []), new(new("province.south"), "Süd", 1, 0, 0, [])],
            Ownerships =
            [
                .. data.Ownerships,
                new(new("province.north"), Blue, GameTime.Start),
                new(new("province.south"), Blue, GameTime.Start),
            ],
            Geometries =
            [
                .. data.Geometries,
                new(new("province.north"), [new MapPolygon(TestWorld.Square(20_000, 10_000, 10_000), [])]),
                new(new("province.south"), [new MapPolygon(TestWorld.Square(20_000, -10_000, 10_000), [])]),
            ],
        };
        var game = new GameSimulation(landlocked, Red);
        Assert.Equal(0, Get(game, 1).SupplyPercent);

        Run(game, 100);
        Assert.Equal((8000, 6000), (Get(game, 1).Strength, Get(game, 1).Organisation));

        Run(game, 400);
        Assert.Empty(game.Divisions);
        Assert.Contains(game.TakeEvents(), happened => happened is DivisionDestroyed);
    }

    [Fact]
    public void Supply_gets_worse_with_the_distance_from_industry()
    {
        // The harbours at both ends are connected, so the last province gets at least what a harbour delivers.
        var world = Create("RRRRRRRRRRRRB", [(Foot, 2), (Foot, 6), (Foot, 11)], province => province == 0 ? 10 : 0);
        var game = new GameSimulation(world.WithSeas([[0, 11]]), Red);

        Assert.Equal([100, 64, 60], game.Divisions.Select(division => division.SupplyPercent));
    }

    [Fact]
    public void A_war_continues_exactly_like_the_original_after_saving()
    {
        var data = Create(
            "RRRRRBBBBBGGG",
            [(Foot, 4), (Foot, 4), (Tank, 3), (Foot, 0), (Foot, 5), (Foot, 6), (Foot, 9), (Tank, 7), (Foot, 10), (Foot, 11)]);
        var game = new GameSimulation(data, Green);
        var other = new GameSimulation(data, Green);
        game.Execute(new DeclareWar(Red, Blue));
        other.Execute(new DeclareWar(Red, Blue));
        for (var i = 0; i < 40; i++)
        {
            Run(game, 37);
            Run(other, 37);
            other = new GameSimulation(data, other.CreateSnapshot());
            Assert.Equal(game.Battles, other.Battles);
        }

        Assert.Contains(game.TakeEvents(), happened => happened is AttackFailed or ProvinceCaptured);
        Assert.Equivalent(game.CreateSnapshot(), other.CreateSnapshot(), strict: true);
    }

    private static GameSimulation Start(string map, params (UnitTypeId Type, int Province)[] divisions) =>
        new(Create(map, divisions), Red);

    private static GameSimulation Start(string map, Func<int, int> industry, params (UnitTypeId Type, int Province)[] divisions) =>
        new(Create(map, divisions, industry), Red);

    private static CommandResult Attack(GameSimulation game, int division, int province) =>
        game.Execute(new MoveDivision(Red, new(division), Province(province)));

    private static DivisionInfo Get(GameSimulation game, int id) => game.Divisions.Single(division => division.Id.Value == id);

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

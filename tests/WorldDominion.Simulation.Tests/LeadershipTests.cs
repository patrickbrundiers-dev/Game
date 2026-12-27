using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Army groups and the computer, which both lead divisions on their own.</summary>
public class LeadershipTests
{
    private const int Year = 365 * 24;

    [Fact]
    public void Army_groups_gather_at_the_border_they_shall_hold()
    {
        var game = new GameSimulation(Create("RRRRBB", [(Foot, 0), (Foot, 0), (Foot, 1)]), Red);
        Assert.Equal(CommandResult.Accepted, game.Execute(new CreateArmyGroup(Red, [new(1), new(2)])));
        var group = Assert.Single(game.ArmyGroups);
        Assert.Equal((Red, 1, ArmyGroupOrder.None, 2), (group.Owner, group.Number, group.Order, group.DivisionCount));

        Assert.Equal(CommandResult.Accepted, game.Execute(new SetArmyGroupOrder(Red, group.Id, ArmyGroupOrder.Hold, Blue)));
        Run(game, 20 * 24);

        Assert.Equal([Province(3), Province(3), Province(1)], game.Divisions.Select(division => division.Location));
    }

    [Fact]
    public void Attacking_army_groups_defeat_a_weaker_enemy_on_their_own()
    {
        var game = new GameSimulation(Create("RRRRBBBB", [(Foot, 3), (Foot, 3), (Foot, 2), (Tank, 2), (Foot, 5)]), Red);
        game.Execute(new CreateArmyGroup(Red, [new(1), new(2), new(3), new(4)]));
        game.Execute(new SetArmyGroupOrder(Red, new(1), ArmyGroupOrder.Attack, Blue));

        // An order to attack waits until there is war.
        Run(game, 240);
        Assert.Equal(Blue, game.World.GetController(Province(4)));

        game.Execute(new DeclareWar(Red, Blue));
        Run(game, 90 * 24);

        Assert.Contains(game.TakeEvents(), happened => happened is CountrySurrendered { Country.Value: "country.b" });
        Assert.Equal(ArmyGroupOrder.None, Assert.Single(game.ArmyGroups).Order);
    }

    [Fact]
    public void Own_orders_take_a_division_out_of_its_group_and_empty_groups_vanish()
    {
        var game = new GameSimulation(Create("RRRRBB", [(Foot, 0), (Foot, 0), (Foot, 5)]), Red);
        game.Execute(new CreateArmyGroup(Red, [new(1), new(2)]));

        game.Execute(new MoveDivision(Red, new(1), Province(1)));
        Assert.Equal([null, new ArmyGroupId(1), null], game.Divisions.Select(division => division.ArmyGroup));

        Assert.Equal(CommandResult.Accepted, game.Execute(new AssignToArmyGroup(Red, null, [new(2)])));
        Assert.Empty(game.ArmyGroups);
    }

    [Fact]
    public void Orders_to_foreign_or_missing_groups_are_rejected()
    {
        var game = new GameSimulation(Create("RRBB", [(Foot, 0), (Foot, 3)]), Red);
        game.Execute(new CreateArmyGroup(Red, [new(1)]));

        Assert.Equal(CommandResult.NotYourDivision, game.Execute(new CreateArmyGroup(Red, [new(1), new(2)])));
        Assert.Equal(CommandResult.NotYourDivision, game.Execute(new CreateArmyGroup(Red, [])));
        Assert.Equal(CommandResult.NotYourArmyGroup, game.Execute(new AssignToArmyGroup(Blue, new(1), [new(2)])));
        Assert.Equal(CommandResult.NotYourDivision, game.Execute(new AssignToArmyGroup(Red, new(1), [new(2)])));
        Assert.Equal(CommandResult.NotYourArmyGroup, game.Execute(new SetArmyGroupOrder(Blue, new(1), ArmyGroupOrder.Hold, Red)));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new SetArmyGroupOrder(Red, new(1), ArmyGroupOrder.Hold, null)));
        Assert.Equal(CommandResult.InvalidCountry, game.Execute(new SetArmyGroupOrder(Red, new(1), ArmyGroupOrder.Hold, Red)));
        Assert.Single(game.ArmyGroups);
    }

    [Fact]
    public void Aggressive_countries_attack_weak_neighbours_but_not_before_their_time()
    {
        var data = Create("BBGGRR", [(Foot, 0), (Foot, 0), (Foot, 1), (Foot, 1), (Foot, 2)]);
        var game = new GameSimulation(
            data with
            {
                Countries = [.. data.Countries.Select(country => country.Id == Blue
                    ? country with { Ai = new AiProfile(100, new GameTime(Year)) }
                    : country)],
            },
            Red);

        Run(game, Year);
        Assert.DoesNotContain(game.TakeEvents(), happened => happened is WarDeclared);

        Run(game, Year);
        var war = Assert.IsType<WarDeclared>(game.TakeEvents().First(happened => happened is WarDeclared));
        Assert.Equal((Blue, Green), (war.Attacker, war.Defender));
        Assert.True(war.AttackerPower * 100 >= war.DefenderPower * 150);
        Assert.Equal(Blue, game.World.GetOwner(Province(2)));
    }

    [Theory]
    [InlineData(3, EconomyMode.Rearmament)]
    [InlineData(5, EconomyMode.Peace)]
    public void Aggressive_countries_arm_only_some_years_before_their_time(int years, EconomyMode expected)
    {
        var game = new GameSimulation(Create("BR", [], _ => 5, new AiProfile(80, new GameTime(years * Year))), Red);

        Run(game, 48);

        Assert.Equal(expected, game.GetCountry(Blue).Economy.Mode);
    }

    [Fact]
    public void Peaceful_countries_begin_no_war_but_guard_their_borders()
    {
        var game = new GameSimulation(Create("BBBBGRR", [(Foot, 0), (Foot, 0), (Foot, 0), (Foot, 4)]), Red);

        Run(game, Year);

        Assert.Empty(game.CreateSnapshot().Wars);
        Assert.All(game.Divisions.Where(division => division.Id.Value <= 3), division => Assert.Equal(Province(3), division.Location));
        Assert.Contains(game.ArmyGroups, group => group.Owner == Blue && group.Order == ArmyGroupOrder.Hold && group.Target == Green);
    }

    [Fact]
    public void The_computer_attacks_the_weakest_enemy_and_holds_against_stronger_ones()
    {
        // Red, the ally of Green, is stronger than Blue.
        var world = Create(
            "GGBBBRR",
            [(Foot, 1), (Foot, 2), (Foot, 3), (Foot, 3), (Foot, 4), (Foot, 5), (Foot, 5), (Foot, 6), (Foot, 6), (Foot, 6)],
            treaties: new TreatyDefinition(TreatyKind.Alliance, Red, Green, GameTime.Start, null));
        var game = new GameSimulation(world with { Goals = [new WarGoal(Blue, Green, GameTime.Start)] }, Red);

        Run(game, 72);

        Assert.True(game.IsAtWar(Blue, Red) && game.IsAtWar(Blue, Green));
        Assert.Equal(ArmyGroupOrder.Attack, OrderAgainst(Green));
        Assert.Equal(ArmyGroupOrder.Hold, OrderAgainst(Red));

        ArmyGroupOrder OrderAgainst(CountryId target) =>
            Assert.Single(game.ArmyGroups, group => group.Owner == Blue && group.Target == target).Order;
    }

    [Fact]
    public void The_computer_gathers_its_army_where_it_attacks()
    {
        // Green is much weaker than Red, and Blue is stronger than both.
        var world = Create(
            "GGBBBRR",
            [(Foot, 1), .. Enumerable.Repeat((Foot, 3), 12), (Foot, 5), (Foot, 5), (Foot, 5), (Foot, 6)],
            treaties: new TreatyDefinition(TreatyKind.Alliance, Red, Green, GameTime.Start, null));
        var game = new GameSimulation(world with { Goals = [new WarGoal(Blue, Green, GameTime.Start)] }, Red);

        Run(game, 72);

        Assert.True(CountAgainst(Green) > 2 * CountAgainst(Red), $"{CountAgainst(Green)} against {CountAgainst(Red)}");

        int CountAgainst(CountryId target)
        {
            var group = Assert.Single(game.ArmyGroups, group => group.Owner == Blue && group.Target == target).Id;
            return game.Divisions.Count(division => division.ArmyGroup == group);
        }
    }

    [Fact]
    public void The_computer_never_acts_for_the_player()
    {
        var game = new GameSimulation(
            Create("RRRRBB", [(Foot, 0), (Foot, 0), (Foot, 0), (Foot, 5)], ai: new(100, GameTime.Start)), Red);

        Run(game, Year / 4);

        Assert.All(game.Divisions.Where(division => division.Owner == Red), division => Assert.Equal(Province(0), division.Location));
        Assert.DoesNotContain(game.ArmyGroups, group => group.Owner == Red);
        Assert.Empty(game.GetCountry(Red).Economy.Queue);
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

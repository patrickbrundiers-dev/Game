using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Tactics that only work in their own situation. The player leads Red, the only country that can learn them here.</summary>
public class TacticsTests
{
    private static readonly TechnologyId Doctrine = new("tech.doctrine");

    [Fact]
    public void Mixed_troops_attack_better_with_combined_arms()
    {
        Assert.Equal((20, 0), Fight(ResearchEffectKind.CombinedArms, "RRBB", [(Foot, 1), (Tank, 1), (Foot, 2)]));
        Assert.Equal((0, 0), Fight(ResearchEffectKind.CombinedArms, "RRBB", [(Foot, 1), (Foot, 1), (Foot, 2)]));
    }

    [Fact]
    public void Every_further_direction_makes_an_encirclement_stronger()
    {
        Assert.Equal((20, 0), Fight(ResearchEffectKind.Encirclement, "RBR", [(Foot, 0), (Foot, 2), (Foot, 1)]));
        Assert.Equal((0, 0), Fight(ResearchEffectKind.Encirclement, "RBR", [(Foot, 0), (Foot, 0), (Foot, 1)]));
    }

    [Fact]
    public void Few_defend_better_against_many()
    {
        Assert.Equal((0, 20), Fight(ResearchEffectKind.Outnumbered, "BBRR", [(Foot, 1), (Foot, 1), (Foot, 2)], Blue));
        Assert.Equal((0, 0), Fight(ResearchEffectKind.Outnumbered, "BBRR", [(Foot, 1), (Foot, 2)], Blue));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 40)]
    [InlineData(9, 100)]
    public void Ships_in_a_pack_fight_better_up_to_a_limit(int squadrons, int bonus)
    {
        var world = World(ResearchEffectKind.Pack, "RGB", [])
            .WithSeas([[0], [1], [2]], [.. Enumerable.Repeat(('R', 1), squadrons), ('B', 1)]);
        var game = new GameSimulation(world, Red);
        game.Execute(new DeclareWar(Red, Blue));

        Run(game, 1);

        var battle = Assert.Single(game.Battles);
        Assert.Equal((bonus, 0), battle.Attacker == Red ? (battle.AttackerTactics, battle.DefenderTactics) : (battle.DefenderTactics, battle.AttackerTactics));
    }

    [Fact]
    public void Tactics_add_to_the_damage_of_the_attack()
    {
        var (plain, trained) = (LossOfDefender(ResearchEffectKind.Research), LossOfDefender(ResearchEffectKind.CombinedArms));

        Assert.Equal(plain * 2, trained, 20.0);

        static int LossOfDefender(ResearchEffectKind kind)
        {
            var game = Begin(World(kind, "RRBB", [(Foot, 1), (Tank, 1), (Tank, 1), (Foot, 2)], 100), Red);
            Run(game, 10);
            return DivisionCondition.Full - Get(game, 4).Organisation;
        }
    }

    [Theory]
    [InlineData(ResearchEffectKind.Research, 0)]
    [InlineData(ResearchEffectKind.CombinedArms, 2)]
    public void Army_groups_count_on_their_tactics(ResearchEffectKind kind, int attackers)
    {
        var game = new GameSimulation(World(kind, "RRBB", [(Foot, 1), (Tank, 1), (Foot, 2), (Foot, 2)], 100), Red);
        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(CommandResult.Accepted, game.Execute(new CreateArmyGroup(Red, [new(1), new(2)])));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetArmyGroupOrder(Red, Assert.Single(game.ArmyGroups).Id, ArmyGroupOrder.Attack, Blue)));

        Run(game, 24);

        Assert.Equal(attackers, game.Divisions.Count(division => division.Owner == Red && division.IsFighting));
    }

    [Theory]
    [InlineData(ResearchEffectKind.Research, 40)]
    [InlineData(ResearchEffectKind.Recovery, 60)]
    public void Well_led_troops_find_their_order_sooner(ResearchEffectKind kind, int recovery)
    {
        var world = World(kind, "RB", [(Foot, 0)], 50);
        var fresh = new GameSimulation(world, Red).CreateSnapshot();
        var tired = fresh with { Divisions = [fresh.Divisions[0] with { Organisation = 5000 }] };
        var game = new GameSimulation(world, tired);

        Run(game, 1);

        Assert.Equal(5000 + recovery, Get(game, 1).Organisation);
    }

    [Fact]
    public void An_improvement_by_tactics_stands_without_a_class_of_units()
    {
        var game = new GameSimulation(World(ResearchEffectKind.Pack, "RB", []), Red);

        Assert.Equal(new ResearchEffect(ResearchEffectKind.Pack, null, 20), Assert.Single(game.GetResearch(Red).Bonuses));
        Assert.Empty(game.GetResearch(Blue).Bonuses);
    }

    /// <summary>What the tactics add for the attackers and the defenders. Everyone of the attacker marches on the first enemy.</summary>
    private static (int Attack, int Defense) Fight(
        ResearchEffectKind kind, string map, (UnitTypeId, int)[] divisions, CountryId? attacker = null)
    {
        var game = Begin(World(kind, map, divisions), attacker ?? Red);
        var battle = Assert.Single(game.Battles);
        return (battle.AttackerTactics, battle.DefenderTactics);
    }

    private static GameSimulation Begin(WorldData world, CountryId attacker)
    {
        var game = new GameSimulation(world, attacker);
        game.Execute(new DeclareWar(attacker, attacker == Red ? Blue : Red));
        var target = game.Divisions.First(division => division.Owner != attacker).Location;
        foreach (var division in game.Divisions.Where(division => division.Owner == attacker).ToList())
        {
            Assert.Equal(CommandResult.Accepted, game.Execute(new MoveDivision(attacker, division.Id, target)));
        }

        Run(game, 1);
        return game;
    }

    private static WorldData World(ResearchEffectKind kind, string map, (UnitTypeId, int)[] divisions, int percent = 20)
    {
        var world = Create(map, divisions);
        return world with
        {
            Countries = [.. world.Countries.Select(country => country with { Research = new ResearchProfile(1930, []) })],
            Technologies =
            [
                new(Doctrine, "Lehre", "", ResearchBranch.Tactics, 1920, 10, [], [new(kind, null, percent)], [new(Red, 1920)], IsNational: true),
            ],
        };
    }

    private static DivisionInfo Get(GameSimulation game, int id) => game.Divisions.Single(division => division.Id.Value == id);

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

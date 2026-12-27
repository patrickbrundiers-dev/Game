using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>
/// Transports, landings, warships and blockades. Neighbouring sea zones are 5° (556 km) apart, the coast is 600 to 700 km
/// away from their centre.
/// </summary>
public class NavalTests
{
    [Fact]
    public void Troops_go_over_sea_if_there_is_no_way_on_land()
    {
        // Green is neutral and lies in between.
        var game = Start("RGR", [(Foot, 0)], [[0], [2]]);

        Assert.Equal(CommandResult.Accepted, Move(game, 1, Province(2)));

        // A day to go aboard and a day to land, the rest is the way at 500 km a day.
        var division = Get(game, 1);
        Assert.Equal([Sea(0), Sea(1), Province(2)], division.Path);
        Assert.Equal((24 + 29) + 26 + (24 + 32), division.HoursToTarget);
        Run(game, 53);
        Assert.Equal(Sea(0), Get(game, 1).Location);
        Run(game, 81);
        Assert.Equal(Sea(1), Get(game, 1).Location);
        Run(game, 1);
        Assert.Equal(Province(2), Get(game, 1).Location);
    }

    [Fact]
    public void The_way_on_land_is_preferred()
    {
        var game = Start("RRR", [(Foot, 0)], [[0, 2]]);

        Move(game, 1, Province(2));

        Assert.Equal([Province(1), Province(2)], Get(game, 1).Path);
    }

    [Fact]
    public void Transports_are_limited_by_the_industry_at_the_coast()
    {
        var world = Create("RGR", [(Foot, 0), (Foot, 0), (Foot, 0)], province => province == 0 ? 4 : 0).WithSeas([[0, 2]]);
        var game = new GameSimulation(world, Red);
        Assert.Equal((2, 2), (game.GetCountry(Red).Transports, game.GetCountry(Red).FreeTransports));

        Assert.Equal(CommandResult.Accepted, Move(game, 1, Province(2)));
        Assert.Equal(CommandResult.Accepted, Move(game, 2, Province(2)));
        Assert.Equal(CommandResult.NoTransports, Move(game, 3, Province(2)));
        Assert.Equal(0, game.GetCountry(Red).FreeTransports);

        // Whoever is under way keeps his ship.
        Run(game, 60);
        Assert.Equal(CommandResult.Accepted, Move(game, 1, Province(0)));

        Run(game, 53);
        Assert.Equal(CommandResult.Accepted, Move(game, 3, Province(2)));
    }

    [Fact]
    public void Troops_at_sea_can_turn_round_but_not_stop()
    {
        var game = Start("RGR", [(Foot, 0)], [[0], [2]]);
        Move(game, 1, Province(2));
        Run(game, 60);

        Assert.Equal(CommandResult.AtSea, game.Execute(new StopDivision(Red, new(1))));
        Assert.Equal(CommandResult.Accepted, Move(game, 1, Province(0)));

        Run(game, 53);
        Assert.Equal(Province(0), Get(game, 1).Location);
    }

    [Fact]
    public void A_stop_in_a_harbour_is_no_shortcut()
    {
        // Green is an ally with a harbour at both ends of the sea, neutral countries lie on both sides of it.
        var world = Create(
            "RYGYR", [(Foot, 0)], treaties: new TreatyDefinition(TreatyKind.Alliance, Red, Green, GameTime.Start, null));
        var game = new GameSimulation(world.WithSeas([[0, 2], [], [], [2, 4]]), Red);

        Move(game, 1, Province(4));

        Assert.Equal([Sea(0), Sea(1), Sea(2), Sea(3), Province(4)], Get(game, 1).Path);
    }

    [Fact]
    public void Ships_stay_at_sea_and_troops_need_a_coast()
    {
        var game = Start("RG", [(Foot, 0)], [[0], [1]], ('R', 0));

        Assert.Equal(CommandResult.NoAccess, Move(game, 2, Province(0)));
        Assert.Equal(CommandResult.NoAccess, Move(game, 1, Sea(0)));
        Assert.Equal(CommandResult.UnknownProvince, Move(game, 2, new SeaZoneId("sea.x")));
        Assert.Equal(CommandResult.AtSea, game.Execute(new CreateArmyGroup(Red, [new(1), new(2)])));
        Assert.Equal(CommandResult.Accepted, Move(game, 2, Sea(1)));

        // 556 km at 480 km a day.
        Run(game, 28);
        Assert.Equal(Sea(1), Get(game, 2).Location);
    }

    [Fact]
    public void An_undefended_coast_is_taken_from_the_sea()
    {
        var game = Start("RGB", [(Foot, 0)], [[0, 2]]);
        game.Execute(new DeclareWar(Red, Blue));
        Move(game, 1, Province(2));

        Run(game, 24 * 5);

        Assert.Equal(Red, game.World.GetController(Province(2)));
    }

    [Fact]
    public void Defenders_throw_a_weak_landing_back_into_the_sea()
    {
        var game = Start("RGB", [(Foot, 0), (Foot, 2)], [[0, 2]]);
        game.Execute(new DeclareWar(Red, Blue));
        Move(game, 1, Province(2));
        Run(game, 54);
        var battle = Assert.Single(game.Battles);
        Assert.Equal((Province(2), Red, Blue), (battle.Place, battle.Attacker, battle.Defender));

        Run(game, 24 * 20);

        Assert.Contains(game.TakeEvents(), happened => happened is AttackFailed { Division.Value: 1 });
        Assert.Equal(Province(0), Get(game, 1).Location);
        Assert.Equal(Blue, game.World.GetController(Province(2)));
    }

    [Fact]
    public void A_landing_has_half_the_power_of_an_attack_on_land()
    {
        Assert.True(LossOfDefender("RGB", [[0, 2]]) * 2 <= LossOfDefender("RB", [[0]]) + 1);

        static int LossOfDefender(string map, int[][] coasts)
        {
            var target = map.Length - 1;
            var game = Start(map, [(Tank, 0), (Tank, target)], coasts);
            game.Execute(new DeclareWar(Red, Blue));
            Move(game, 1, Province(target));
            for (var hour = 0; hour < 48 && !Get(game, 2).IsFighting; hour++)
            {
                Run(game, 1);
            }

            Run(game, 1);
            return DivisionCondition.Full - Get(game, 2).Organisation;
        }
    }

    [Fact]
    public void Hostile_fleets_fight_and_the_loser_leaves_the_zone()
    {
        var game = Start("RGB", [], [[0], [1], [2]], ('R', 1), ('R', 1), ('R', 1), ('B', 1));
        game.Execute(new DeclareWar(Red, Blue));

        Run(game, 1);
        var battle = Assert.Single(game.Battles);
        Assert.Equal((Sea(1), 3, 1), (battle.Place, battle.AttackerCount, battle.DefenderCount));

        Run(game, 24 * 10);
        Assert.DoesNotContain(game.Divisions, division => division.Owner == Blue && division.Location == Sea(1) && !division.IsRetreating);
    }

    [Fact]
    public void Enemy_fleets_attack_transports_but_an_escort_protects_them()
    {
        Assert.InRange(Cross(), 1, DivisionCondition.Full * 8 / 10);
        Assert.Equal(DivisionCondition.Full, Cross([.. Enumerable.Range(0, 9).Select(i => ('R', i / 3))]));

        static int Cross(params (char, int)[] escort)
        {
            // The enemy lies in the middle zone, and Blue has nothing else, so the way cannot lead around it.
            var game = Start("RGRB", [(Foot, 0)], [[0], [], [2]], [('B', 1), ('B', 1), .. escort]);
            game.Execute(new DeclareWar(Red, Blue));

            // A slow landing would hide the losses behind a recovery, so only the time at sea counts.
            Assert.Equal(CommandResult.Accepted, Move(game, 1, Province(2)));
            var lowest = DivisionCondition.Full;
            for (var hour = 0; hour < 24 * 30; hour++)
            {
                Run(game, 1);
                var division = Get(game, 1);
                lowest = Math.Min(lowest, division.Strength);
                if (division.Location == Province(2))
                {
                    break;
                }
            }

            return lowest;
        }
    }

    [Fact]
    public void Troops_avoid_closed_zones_if_there_is_another_way()
    {
        // Zones 0 and 2 are linked by the hostile zone 1 and by the empty zone 3.
        var world = Create("RGRB", [(Foot, 0)]).WithSeas([[0], [], [2], []], ('B', 1));
        world = world with
        {
            Seas =
            [
                world.Seas[0] with { Links = [Sea(1), Sea(3)] },
                world.Seas[1],
                world.Seas[2],
                world.Seas[3] with { Links = [Sea(0), Sea(2)] },
            ],
        };
        var game = new GameSimulation(world, Red);
        game.Execute(new DeclareWar(Red, Blue));

        Move(game, 1, Province(2));

        Assert.Equal([Sea(0), Sea(3), Sea(2), Province(2)], Get(game, 1).Path);
    }

    [Fact]
    public void Whoever_holds_a_strait_decides_who_passes()
    {
        // The green province 1 guards the only way from zone 0 to zone 1.
        Assert.Equal(CommandResult.Accepted, Cross("RGRB", isWar: false));
        Assert.Equal(CommandResult.NoPath, Cross("RGRB", isWar: true));
        Assert.Equal(CommandResult.Accepted, Cross("RRGR", isWar: true, target: 3));
        Assert.Equal(CommandResult.NoPath, Cross("RBGR", isWar: true, target: 3));

        static CommandResult Cross(string map, bool isWar, int target = 2)
        {
            var world = Create(map, [(Foot, 0)]).WithSeas([[0], [target]]) with { Straits = [new(Sea(1), Sea(0), [Province(1)])] };
            var game = new GameSimulation(world, Red);
            if (isWar)
            {
                game.Execute(new DeclareWar(Red, map.Contains('B', StringComparison.Ordinal) ? Blue : Green));
            }

            return Move(game, 1, Province(target));
        }
    }

    [Fact]
    public void Supplies_cross_the_sea_unless_a_fleet_closes_it()
    {
        Assert.Equal(60, SupplyOverseas());
        Assert.Equal(0, SupplyOverseas(('B', 1)));

        static int SupplyOverseas(params (char, int)[] ships)
        {
            var world = Create("RGRB", [(Foot, 2)], province => province == 0 ? 10 : 0).WithSeas([[0], [], [2]], ships);
            var game = new GameSimulation(world, Red);
            game.Execute(new DeclareWar(Red, Blue));
            return Get(game, 1).SupplyPercent;
        }
    }

    [Fact]
    public void Warships_are_built_at_the_coast()
    {
        var world = Create("RRG", [], province => province == 0 ? 50 : 0);
        Assert.Equal(
            CommandResult.NoHarbour,
            new GameSimulation(world.WithSeas([[2]]), Red).Execute(new ProduceDivision(Red, Ship)));

        var game = new GameSimulation(world.WithSeas([[2], [1]]), Red);
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, Ship)));
        Run(game, 24 * 60);

        Assert.Equal(Sea(1), Assert.Single(game.Divisions).Location);
        Assert.Equal((0, 1), (game.GetCountry(Red).DivisionCount, game.GetCountry(Red).SquadronCount));
    }

    [Fact]
    public void Older_games_get_the_fleets_of_the_scenario()
    {
        var world = Create("RB", [(Foot, 0)]).WithSeas([[0, 1]], ('R', 0), ('B', 0));
        var start = new GameSimulation(world, Red).CreateSnapshot();
        var old = start with
        {
            LacksFleets = true,
            NextDivision = new(9),
            Divisions = [start.Divisions[0] with { Id = new(8) }],
            Owners = [.. start.Owners.Select(owner => owner with { Country = Red, Controller = Red })],
        };

        var game = new GameSimulation(world, old);

        // Blue does not exist any more.
        Assert.Equal([8, 9], game.Divisions.Select(division => division.Id.Value));
        Assert.Equal(new DivisionId(10), game.CreateSnapshot().NextDivision);
        Assert.False(game.CreateSnapshot().LacksFleets);
    }

    [Fact]
    public void A_war_at_sea_continues_exactly_like_the_original_after_saving()
    {
        var world = Create("RRGGBB", [(Foot, 0), (Foot, 0), (Foot, 0), (Tank, 1), (Foot, 4), (Foot, 5)], _ => 6, new AiProfile(50, GameTime.Start))
            .WithSeas([[0, 1], [2], [4, 5]], ('R', 0), ('R', 0), ('B', 2), ('B', 2), ('G', 1));
        var original = new GameSimulation(world, Green);
        original.Execute(new DeclareWar(Green, Blue));
        for (var division = 1; division <= 3; division++)
        {
            original.Execute(new MoveDivision(Red, new(division), Province(4)));
        }

        for (var day = 0; day < 60; day++)
        {
            Run(original, 31);
            var copy = new GameSimulation(world, original.CreateSnapshot());
            Run(original, 5);
            Run(copy, 5);
            Assert.Equivalent(original.CreateSnapshot(), copy.CreateSnapshot(), strict: true);
        }
    }

    [Fact]
    public void Impossible_places_in_saved_games_are_rejected()
    {
        var world = Create("RG", [(Foot, 0)]).WithSeas([[0, 1]], ('R', 0));
        var start = new GameSimulation(world, Red).CreateSnapshot();

        Rejects(start.Divisions[0] with { Location = Sea(0) });
        Rejects(start.Divisions[0] with { Location = Sea(7), Path = [Province(0)], StageHoursLeft = 1 });
        Rejects(start.Divisions[1] with { Location = Province(0) });
        Rejects(start.Divisions[1] with { Path = [Province(0)], StageHoursLeft = 1 });

        void Rejects(DivisionSnapshot division) => Assert.Throws<ArgumentException>(() => new GameSimulation(world, start with
        {
            Divisions = [.. start.Divisions.Select(other => other.Id == division.Id ? division : other)],
        }));
    }

    [Fact]
    public void The_computer_lands_where_the_enemy_is_weak()
    {
        // Red is led by the computer and can reach Blue only by sea.
        var world = Create("RRGBB", [.. Enumerable.Repeat((Foot, 0), 9)], province => province == 0 ? 40 : 0)
            .WithSeas([[0, 1], [3, 4]], ('R', 0), ('R', 0));
        var game = new GameSimulation(world, Blue);
        game.Execute(new DeclareWar(Blue, Red));

        Run(game, 24 * 30);

        Assert.Contains(game.TakeEvents(), happened => happened is ProvinceCaptured { By.Value: "country.r" });
    }

    [Fact]
    public void The_computer_sends_its_fleet_against_a_weaker_one()
    {
        var world = Create("RGB", []).WithSeas([[0], [2]], ('R', 0), ('R', 0), ('R', 0), ('B', 1));
        var game = new GameSimulation(world, Blue);
        game.Execute(new DeclareWar(Blue, Red));

        Run(game, 24 * 5);

        Assert.Contains(game.Divisions, division => division.Owner == Red && division.Location == Sea(1));
    }

    private static GameSimulation Start(
        string map, (UnitTypeId Type, int Province)[] divisions, int[][] coasts, params (char Owner, int Zone)[] ships) =>
        new(Create(map, divisions).WithSeas(coasts, ships), Red);

    private static CommandResult Move(GameSimulation game, int division, PlaceId target) =>
        game.Execute(new MoveDivision(Red, new(division), target));

    private static DivisionInfo Get(GameSimulation game, int division) =>
        game.Divisions.Single(info => info.Id == new DivisionId(division));

    private static void Run(GameSimulation game, int hours) =>
        Assert.Equal(hours, game.Advance(hours, TestContext.Current.CancellationToken));
}

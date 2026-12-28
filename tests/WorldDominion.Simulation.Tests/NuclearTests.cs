using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

/// <summary>Building and using nuclear weapons, what they leave behind, and how the fear of them works.</summary>
public class NuclearTests
{
    private const int Day = 24;
    private const int Month = 30 * Day;
    private const int People = 1_000_000;
    private static readonly TechnologyId Bomb = new("tech.bomb");
    private static readonly TechnologyId Rocket = new("tech.rocket");
    private static readonly TechnologyId Submarine = new("tech.submarine");
    private static readonly TechnologyId Shield = new("tech.shield");

    [Fact]
    public void Only_a_country_with_the_technology_can_begin_a_programme()
    {
        var game = new GameSimulation(World("RB", []), Red);

        Assert.Equal(CommandResult.NotResearched, game.Execute(new SetNuclearProgram(Red, 10)));
        Assert.False(game.GetNuclear(Red).CanBuild);

        game = new GameSimulation(World("RB", [], (Red, Bomb)), Red);
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetNuclearProgram(Red, NuclearForce.MostPercent + 1)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetNuclearProgram(Red, -1)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetNuclearProgram(Red, 10)));
        Assert.Equal((10, 100), (game.GetNuclear(Red).Force.Percent, game.GetNuclear(Red).Yield));
    }

    [Fact]
    public void Plants_come_first_and_then_one_warhead_after_the_other()
    {
        var game = new GameSimulation(World("RB", [], (Red, Bomb)), Red);
        game.Execute(new SetNuclearProgram(Red, 20));
        var info = game.GetNuclear(Red);
        Assert.True(info.WorkPerDay > 0);
        var days = (int)((info.Needed + info.WorkPerDay - 1) / info.WorkPerDay);

        Run(game, (days - 1) * Day);
        Assert.False(game.GetNuclear(Red).Force.HasPlants);
        Run(game, 2 * Day);
        Assert.True(game.GetNuclear(Red).Force.HasPlants);
        Assert.Equal(0, game.GetNuclear(Red).Force.Warheads);

        var needed = game.GetNuclear(Red).Needed;
        Assert.True(needed < info.Needed);
        Run(game, (int)(3 * needed / info.WorkPerDay) * Day);
        Assert.InRange(game.GetNuclear(Red).Force.Warheads, 2, 3);
        var power = Assert.Single(game.TakeEvents().OfType<NuclearPowerEmerged>());
        Assert.Equal((Red, true), (power.Country, power.IsFirst));
        Assert.Contains(game.News, item => item.Kind == NewsKind.NuclearPower && item.First == Red && item.Number == 1);
    }

    [Fact]
    public void The_programme_takes_its_work_from_everything_else()
    {
        var (plain, armed) = (new GameSimulation(World("RB", [], (Red, Bomb)), Red), new GameSimulation(World("RB", [], (Red, Bomb)), Red));
        armed.Execute(new SetNuclearProgram(Red, 20));

        Run(plain, 2 * Day);
        Run(armed, 2 * Day);

        Assert.True(armed.GetCountry(Red).Economy.Budget.Taxes < plain.GetCountry(Red).Economy.Budget.Taxes);
    }

    [Fact]
    public void An_arsenal_that_is_too_large_shrinks()
    {
        var game = Start(World("RB", [], (Red, Bomb)), Red, (Red, 50_000));

        Run(game, 10 * Day);

        Assert.InRange(game.GetNuclear(Red).Force.Warheads, 49_980, 49_992);
        Assert.Equal(CommandResult.NotEnoughWarheads, game.Execute(new ScrapWarheads(Red, 60_000)));
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new ScrapWarheads(Red, 0)));
        Assert.Equal(CommandResult.Accepted, game.Execute(new ScrapWarheads(Red, 40_000)));
        Assert.InRange(game.GetNuclear(Red).Force.Warheads, 9_980, 9_992);
    }

    [Fact]
    public void A_strike_needs_a_war_warheads_and_a_way_to_the_target()
    {
        var game = Start(World("RRBBG", [], (Red, Bomb)), Red, (Red, 5));
        Assert.Equal(CommandResult.NotAtWar, Strike(game, 3));
        game.Execute(new DeclareWar(Red, Blue));

        Assert.Equal(CommandResult.OutOfReach, Strike(game, 3));
        Assert.Equal(CommandResult.NotEnoughWarheads, Strike(game, 3, 6));
        Assert.Equal(CommandResult.InvalidValue, Strike(game, 3, 0));
        Assert.Equal(CommandResult.InvalidValue, Strike(game, 3, NuclearForce.MostPerStrike + 1));
        Assert.Equal(CommandResult.NotAtWar, Strike(game, 4));
        Assert.Equal(CommandResult.UnknownProvince, game.Execute(new LaunchNuclearStrike(Red, new("province.nowhere"), 1)));

        // Bombers reach two provinces far.
        game = Start(World("RRBBG", [], (Red, Bomb)).WithWings((Bomber, 1)), Red, (Red, 5));
        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(CommandResult.Accepted, Strike(game, 3));
        Assert.Equal(4, game.GetNuclear(Red).Force.Warheads);
    }

    [Fact]
    public void A_strike_kills_people_and_destroys_factories_works_and_troops()
    {
        var world = World("RBB", [(Foot, 1), (Foot, 2)], (Red, Bomb), (Red, Rocket));
        var game = Start(world, Red, (Red, 5));
        game.Execute(new DeclareWar(Red, Blue));

        Assert.Equal(CommandResult.Accepted, Strike(game, 1, 2));

        var struck = game.GetProvince(Province(1));
        Assert.Equal((People - 200_000, 18), (struck.Population, struck.Industry));
        Assert.Equal((40, 30), (struck.DamagePercent, struck.FalloutPercent));
        Assert.Equal(DivisionCondition.Full * 36 / 100, game.Divisions.First(division => division.Location == Province(1)).Strength);
        var spared = game.GetProvince(Province(2));
        Assert.Equal((People, 20, 0, 0), (spared.Population, spared.Industry, spared.DamagePercent, spared.FalloutPercent));
        var strike = Assert.Single(game.TakeEvents().OfType<NuclearStrike>());
        Assert.Equal((Red, Blue, 2, 2, 200_000L, false), (strike.By, strike.Against, strike.Launched, strike.Arrived, strike.Dead, strike.IsRetaliation));
        Assert.Contains(game.News, item => item.Kind == NewsKind.NuclearStrike && item.Number == 200 && item.Subject == Province(1).Value);
        Assert.Equal(0, game.NuclearWinterPercent);
    }

    [Fact]
    public void In_a_very_large_province_one_warhead_reaches_only_a_part()
    {
        var world = World("RB", [], (Red, Bomb), (Red, Rocket));
        world = world with { Provinces = [.. world.Provinces.Select(province => province with { Population = 20_000 })] };
        var game = Start(world, Red, (Red, 5));
        game.Execute(new DeclareWar(Red, Blue));

        Strike(game, 1, 5);

        var struck = game.GetProvince(Province(1));
        Assert.Equal((19_500_000, 15, 10, 7), (struck.Population, struck.Industry, struck.DamagePercent, struck.FalloutPercent));
    }

    [Fact]
    public void The_answer_goes_where_most_factories_are()
    {
        var world = World("RRB", [], (Red, Bomb), (Red, Rocket), (Blue, Bomb), (Blue, Rocket));
        world = world with { Provinces = [.. world.Provinces.Select((province, i) => i == 0 ? province with { Industry = 80 } : province)] };
        var game = Start(world, Red, (Red, 2), (Blue, 20));
        game.Execute(new DeclareWar(Red, Blue));

        Strike(game, 2, 2);

        Assert.Equal((80 - 3, 20 - 1), (game.GetProvince(Province(0)).Industry, game.GetProvince(Province(1)).Industry));
    }

    [Fact]
    public void Contaminated_ruins_cannot_be_repaired_for_years()
    {
        var game = Start(World("RBB", [], (Red, Bomb), (Red, Rocket)), Red, (Red, 5));
        game.Execute(new DeclareWar(Red, Blue));
        Strike(game, 1, 5);
        Assert.Equal((90, 75), (game.GetProvince(Province(1)).DamagePercent, game.GetProvince(Province(1)).FalloutPercent));
        var people = game.GetProvince(Province(1)).Population;

        Run(game, 6 * Month);
        var later = game.GetProvince(Province(1));
        Assert.InRange(later.FalloutPercent, 60, 70);
        Assert.InRange(later.DamagePercent, later.FalloutPercent, later.FalloutPercent + 3);
        Assert.True(later.Population < people);

        Run(game, 10 * 12 * Month);
        Assert.InRange(game.GetProvince(Province(1)).FalloutPercent, 0, 5);
    }

    [Fact]
    public void The_victim_strikes_back_at_once_unless_it_does_not_want_to()
    {
        var world = World("RBB", [], (Red, Bomb), (Red, Rocket), (Blue, Bomb), (Blue, Rocket));
        var game = Start(world, Red, (Red, 5), (Blue, 10));
        game.Execute(new DeclareWar(Red, Blue));

        Strike(game, 1, 2);

        var strikes = game.TakeEvents().OfType<NuclearStrike>().ToArray();
        Assert.Equal([false, true], strikes.Select(strike => strike.IsRetaliation));
        Assert.Equal((Blue, Red, 4), (strikes[1].By, strikes[1].Against, strikes[1].Launched));
        Assert.Equal((1, 5), (game.GetNuclear(Red).Force.Warheads, game.GetNuclear(Blue).Force.Warheads));
        Assert.True(game.GetProvince(Province(0)).Population < People);

        game = Start(world, Blue, (Red, 5), (Blue, 10));
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetRetaliation(Blue, false)));
        game.Execute(new DeclareWar(Red, Blue));
        Strike(game, 1);
        Assert.Single(game.TakeEvents().OfType<NuclearStrike>());
    }

    [Fact]
    public void Fighters_stop_bombers_and_a_shield_stops_missiles()
    {
        var bombers = Start(World("RRBB", [], (Red, Bomb)).WithWings((Bomber, 1), (Fighter, 2)), Red, (Red, 5));
        Assert.Equal(100, bombers.GetStrikeChance(Red, Province(2)));
        bombers.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(60, bombers.GetStrikeChance(Red, Province(2)));

        var missiles = Start(World("RRBB", [], (Red, Bomb), (Red, Rocket), (Blue, Shield)), Red, (Red, 400));
        missiles.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(50, missiles.GetStrikeChance(Red, Province(2)));
        for (var i = 0; i < 10; i++)
        {
            Strike(missiles, 3, 20);
        }

        Assert.InRange(missiles.TakeEvents().OfType<NuclearStrike>().Sum(strike => strike.Arrived), 75, 125);
    }

    [Fact]
    public void Strikes_bring_a_country_closer_to_giving_up_but_never_all_the_way()
    {
        var game = Start(World("RRBBBBBB", [], (Red, Bomb), (Red, Rocket)), Red, (Red, 100));
        game.Execute(new DeclareWar(Red, Blue));
        Assert.Equal(0, game.GetCountry(Blue).SurrenderPercent);

        Strike(game, 3, 10);
        Strike(game, 4, 10);

        Assert.Equal(NuclearForce.MostShock, game.GetCountry(Blue).SurrenderPercent);
        Run(game, 1);
        Assert.True(game.IsAtWar(Red, Blue));
        Run(game, 100 * Day);
        Assert.InRange(game.GetCountry(Blue).SurrenderPercent, NuclearForce.MostShock - 11, NuclearForce.MostShock - 9);
    }

    [Theory]
    [InlineData(-10, true)]
    [InlineData(10, false)]
    public void The_world_condemns_the_first_strike_once_there_is_an_order(int orderInDays, bool isCondemned)
    {
        var start = GameTime.Start.HoursSinceStart;
        var world = World("RBG", [], (Red, Bomb), (Red, Rocket)) with
        {
            StartTime = new GameTime(start + (20 * Day)),
            Order = new WorldOrder(new GameTime(start + ((20 + orderInDays) * Day)), 2),
        };
        var game = Start(world, Red, (Red, 5));
        game.Execute(new DeclareWar(Red, Blue));

        Strike(game, 1);

        Assert.Contains(game.GetRelation(Blue, Red).Reasons, reason => reason.Kind == RelationReasonKind.Devastated);
        Assert.Equal(isCondemned, game.GetRelation(Green, Red).Reasons.Any(reason => reason.Kind == RelationReasonKind.Appalled));
    }

    [Fact]
    public void Many_strikes_darken_the_sky_and_the_whole_world_starves()
    {
        var game = Start(World("RBBG", [], (Red, Bomb), (Red, Rocket)), Red, (Red, 400));
        game.Execute(new DeclareWar(Red, Blue));
        var output = game.GetCountry(Green).Economy.DailyOutput;
        var people = game.GetProvince(Province(3)).Population;
        for (var i = 0; i < 20; i++)
        {
            Strike(game, 1 + (i % 2), 20);
        }

        Assert.Equal(Red, Assert.Single(game.TakeEvents().OfType<NuclearWinterBegan>()).By);
        Assert.InRange(game.NuclearWinterPercent, 70, 85);
        Assert.InRange(game.GetCountry(Green).Economy.DailyOutput, output * 45 / 100, output * 60 / 100);

        Run(game, 24 * Month);
        Assert.InRange(game.GetProvince(Province(3)).Population, people * 60 / 100, people * 85 / 100);
        Run(game, 15 * 12 * Month);
        Assert.Equal(0, game.NuclearWinterPercent);
        Assert.True(game.GetCountry(Green).Economy.DailyOutput >= output);
    }

    [Fact]
    public void Deterrence_counts_the_warheads_that_would_survive_and_arrive()
    {
        var world = World("RBG", [], (Red, Bomb), (Red, Rocket), (Blue, Bomb), (Blue, Rocket));
        Assert.Equal(0, Count(Start(world, Red, (Red, 50))));
        Assert.Equal(40, Count(Start(world, Red, (Blue, 40))));
        Assert.Equal(15, Count(Start(world, Red, (Red, 50), (Blue, 40))));
        Assert.Equal(4, Count(Start(world, Red, (Red, 200), (Blue, 40))));

        var submarines = World("RBG", [], (Blue, Bomb), (Blue, Rocket), (Blue, Submarine), (Red, Shield));
        Assert.Equal(12, Count(Start(submarines, Red, (Red, 200), (Blue, 40))));

        // Without missiles or bombers there is nothing to fear.
        Assert.Equal(0, Count(Start(World("RBG", [], (Blue, Bomb)), Red, (Blue, 40))));

        static int Count(GameSimulation game) => game.GetDeterrence(Blue, Red).Warheads;
    }

    [Fact]
    public void An_ally_with_nuclear_weapons_protects_as_well()
    {
        var world = World("RBG", [], (Green, Bomb), (Green, Rocket)) with { Treaties = [new(TreatyKind.Alliance, Blue, Green, GameTime.Start, null)] };
        var game = Start(world, Red, (Green, 10));

        var deterrence = game.GetDeterrence(Blue, Red);

        Assert.Equal(10, deterrence.Warheads);
        Assert.Equal([Green], deterrence.Protectors);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(10, false)]
    public void The_computer_does_not_attack_who_can_strike_back(int warheads, bool isAttacked)
    {
        var world = World("RRRBG", [(Foot, 0), (Foot, 1), (Foot, 2), (Foot, 2), (Foot, 3)], (Blue, Bomb), (Blue, Rocket));
        world = world with
        {
            Countries = [.. world.Countries.Select(country => country.Id == Red ? country with { Ai = new AiProfile(200, GameTime.Start) } : country)],
        };
        var game = Start(world, Green, (Blue, warheads));

        Run(game, 100 * Day);

        Assert.Equal(isAttacked, game.TakeEvents().OfType<WarDeclared>().Any(war => war.Attacker == Red && war.Defender == Blue));
    }

    [Fact]
    public void The_computer_uses_them_when_all_is_lost()
    {
        var world = World("RRBBB", [(Foot, 1), (Foot, 1), (Foot, 1)], (Blue, Bomb), (Blue, Rocket));
        var calm = Start(world, Red, (Blue, 6));
        calm.Execute(new DeclareWar(Red, Blue));
        var snapshot = calm.CreateSnapshot();
        Run(calm, 31 * Day);
        Assert.Empty(calm.TakeEvents().OfType<NuclearStrike>());

        // The capital is lost already.
        var lost = new GameSimulation(world, snapshot with
        {
            Owners = [.. snapshot.Owners.Select(owner => owner.Province == Province(2) ? owner with { Controller = Red } : owner)],
        });
        Assert.True(lost.GetCountry(Blue).SurrenderPercent >= 70 && lost.IsAtWar(Red, Blue));
        Run(lost, 31 * Day);
        Assert.Contains(lost.TakeEvents().OfType<NuclearStrike>(), strike => strike.By == Blue && strike.Against == Red);
    }

    [Fact]
    public void The_computer_arms_only_against_an_opponent()
    {
        var world = World("RRBBG", [], (Red, Bomb), (Blue, Bomb)) with { StartTime = GameTime.Start };
        var game = new GameSimulation(world, Green);
        Run(game, 31 * Day);
        Assert.Equal(0, game.GetNuclear(Red).Force.Percent);

        // Weapons that are too expensive are left to others, so the industry has to be large.
        world = World("RRBBG", [], industry: 500, (Red, Bomb), (Blue, Bomb));
        var war = new GameSimulation(world, Green);
        var snapshot = war.CreateSnapshot();
        war = new GameSimulation(world, snapshot with { Wars = [new War(Blue, Red, GameTime.Start)] });
        Run(war, 31 * Day);
        Assert.True(war.GetNuclear(Red).Force.Percent > 0);
        Assert.True(war.GetNuclear(Blue).Force.Percent > 0);
    }

    [Fact]
    public void A_peace_treaty_takes_the_weapons_away()
    {
        var world = World("RB", [], (Red, Bomb));
        var snapshot = Start(world, Red, (Red, 8)).CreateSnapshot();
        var game = new GameSimulation(world, snapshot with { Duties = [new PeaceDuty(Red, Blue, 0, true, new GameTime(5000))] });
        Assert.Equal(CommandResult.Disarmed, game.Execute(new SetNuclearProgram(Red, 10)));

        Run(game, Day + 1);

        Assert.Equal((0, false), (game.GetNuclear(Red).Force.Warheads, game.GetNuclear(Red).Force.HasPlants));
        Assert.Empty(game.NuclearPowers);
    }

    [Fact]
    public void A_loaded_game_goes_on_in_the_same_way()
    {
        var world = World("RRBBG", [(Foot, 1), (Foot, 2)], (Red, Bomb), (Red, Rocket), (Blue, Bomb), (Blue, Rocket), (Blue, Shield));
        var game = Start(world, Red, (Red, 30), (Blue, 30));
        game.Execute(new DeclareWar(Red, Blue));
        game.Execute(new SetNuclearProgram(Red, 12));
        Strike(game, 3, 7);
        Run(game, 5 * Day);
        var loaded = new GameSimulation(world, game.CreateSnapshot());

        foreach (var copy in new[] { game, loaded })
        {
            Strike(copy, 2, 9);
            Run(copy, 40 * Day);
        }

        var (first, second) = (game.CreateSnapshot(), loaded.CreateSnapshot());
        Assert.NotNull(first.Nuclear);
        Assert.Equal(first.Nuclear!.Forces, second.Nuclear!.Forces);
        Assert.Equal(first.Nuclear.Fallout, second.Nuclear.Fallout);
        Assert.Equal(first.Nuclear.Soot, second.Nuclear.Soot);
        Assert.Equal(first.Populations, second.Populations);
    }

    [Fact]
    public void Impossible_saved_values_are_rejected()
    {
        var world = World("RB", [], (Red, Bomb));
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        Assert.Null(snapshot.Nuclear);
        NuclearSnapshot[] wrong =
        [
            new([new(Red, 21)], [], 0),
            new([new(Country('X'), 1)], [], 0),
            new([new(Red, 1), new(Red, 2)], [], 0),
            new([new(Red, Warheads: -1)], [], 0),
            new([new(Red, Shock: 61)], [], 0),
            new([], [new(Province(0), 1001)], 0),
            new([], [new(new("province.nowhere"), 1)], 0),
            new([], [], -1),
        ];

        Assert.All(wrong, nuclear => Assert.ThrowsAny<ArgumentException>(() => new GameSimulation(world, snapshot with { Nuclear = nuclear })));
    }

    private static CommandResult Strike(GameSimulation game, int province, int warheads = 1) =>
        game.Execute(new LaunchNuclearStrike(Red, Province(province), warheads));

    private static GameSimulation Start(WorldData world, CountryId player, params (CountryId Country, int Warheads)[] forces)
    {
        var snapshot = new GameSimulation(world, player).CreateSnapshot();
        return new GameSimulation(world, snapshot with
        {
            Nuclear = new([.. forces.OrderBy(force => force.Country).Select(force => new NuclearForce(force.Country, HasPlants: true, Warheads: force.Warheads, IsKnown: true))], [], 0),
        });
    }

    private static WorldData World(string map, (UnitTypeId, int)[] divisions, params (CountryId Country, TechnologyId Technology)[] known) =>
        World(map, divisions, 20, known);

    /// <summary>Every province has a million inhabitants. The countries know the technologies from the start, and nobody else can learn them.</summary>
    private static WorldData World(string map, (UnitTypeId, int)[] divisions, int industry, params (CountryId Country, TechnologyId Technology)[] known)
    {
        var world = Create(map, divisions, _ => industry);
        return world with
        {
            Countries = [.. world.Countries.Select(country => country with { Research = new ResearchProfile(1930, []) })],
            Provinces = [.. world.Provinces.Select(province => province with { Population = People / 1000 })],
            Technologies =
            [
                .. new[]
                {
                    (Bomb, ResearchEffectKind.Warheads, 100), (Rocket, ResearchEffectKind.Missiles, 100),
                    (Submarine, ResearchEffectKind.SecondStrike, 60), (Shield, ResearchEffectKind.Interception, 50),
                }.Select(entry => new TechnologyDefinition(
                    entry.Item1, entry.Item1.Value, "", ResearchBranch.Weapons, 1920, 10, [], [new(entry.Item2, null, entry.Item3)],
                    [.. known.Where(pair => pair.Technology == entry.Item1).Select(pair => new TechnologyOrigin(pair.Country, 1920))], IsNational: true)),
            ],
        };
    }

    private static void Run(GameSimulation game, int hours) => game.Advance(hours, TestContext.Current.CancellationToken);
}

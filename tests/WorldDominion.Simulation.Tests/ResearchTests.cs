using WorldDominion.Contracts;
using static WorldDominion.Simulation.Tests.LineWorld;

namespace WorldDominion.Simulation.Tests;

public sealed class ResearchTests
{
    private const int Day = 24;
    private static readonly TechnologyId Old = new("tech.old");
    private static readonly TechnologyId Rifle = new("tech.rifle");
    private static readonly TechnologyId Engine = new("tech.engine");
    private static readonly TechnologyId Laser = new("tech.laser");
    private static readonly UnitTypeId Beam = new("unit.beam");

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Countries_begin_with_what_the_scenario_says_and_choose_the_oldest_technology_next()
    {
        var game = Start();

        game.Advance(1, Token);

        Assert.Equal([Old], Known(game));
        Assert.Equal([Rifle], game.GetResearch(Red).Queue);
        Assert.True(game.GetResearch(Red).Technologies[1].ProgressPercent > 0);
    }

    [Fact]
    public void Output_grows_with_the_square_root_of_the_factories()
    {
        Assert.Equal(500, Start(industry: 0).GetResearch(Red).Output);
        Assert.Equal(2_500, Start(industry: 4).GetResearch(Red).Output);
        Assert.Equal(4_500, Start(industry: 16).GetResearch(Red).Output);
    }

    [Fact]
    public void A_finished_technology_is_reported_and_the_next_one_begins()
    {
        // Rifles cost 25 points, and four factories make 2.5 a day.
        var game = Start(industry: 4);

        game.Advance((9 * Day) + 1, Token);
        Assert.Equal([Old, Rifle], Known(game));

        // Both countries finish on the same day, but only one can be the first.
        var learned = game.TakeEvents().OfType<TechnologyLearned>().ToArray();
        Assert.Equal([Rifle, Rifle], learned.Select(entry => entry.Technology));
        Assert.Single(learned, entry => entry.IsFirst);
        game.Advance(Day, Token);
        Assert.Equal([Engine], game.GetResearch(Red).Queue);
    }

    [Fact]
    public void Early_technologies_cost_more_and_strengths_less()
    {
        var ordinary = Start().GetResearch(Red).Technologies;
        var strong = Start(strengths: [ResearchBranch.Weapons]).GetResearch(Red).Technologies;

        Assert.Equal(25_000, ordinary[1].Price);
        Assert.True(ordinary[3].Price > 10 * 100_000L);
        Assert.Equal(ordinary[3].Price * 100 / 125, strong[3].Price);
        Assert.Equal(ordinary[1].Price, strong[1].Price);
    }

    [Fact]
    public void What_others_know_is_cheaper()
    {
        var world = Research("RB");
        var game = new GameSimulation(
            world with { Countries = [.. world.Countries.Select(country => country.Id == Blue ? country with { Research = new(1933, []) } : country)] }, Red);

        var rifle = game.GetResearch(Red).Technologies[1];

        Assert.Equal((1, 23_500), (rifle.KnownBy, rifle.Price));
    }

    [Fact]
    public void Choosing_a_technology_adds_everything_it_requires()
    {
        var game = Start();

        Assert.Equal(CommandResult.Accepted, game.Execute(new QueueResearch(Red, Laser)));

        Assert.Equal([Rifle, Engine, Laser], game.GetResearch(Red).Queue);
        Assert.Equal(CommandResult.AlreadyResearched, game.Execute(new QueueResearch(Red, Engine)));
        Assert.Equal(CommandResult.AlreadyResearched, game.Execute(new QueueResearch(Red, Old)));
        Assert.Equal(CommandResult.UnknownTechnology, game.Execute(new QueueResearch(Red, new("tech.magic"))));
    }

    [Fact]
    public void Cancelling_removes_what_depends_on_it_and_keeps_the_progress()
    {
        var game = Start(industry: 4);
        game.Execute(new SetAutomaticResearch(Red, false));
        game.Execute(new QueueResearch(Red, Laser));
        game.Advance(4 * Day, Token);

        Assert.Equal(CommandResult.Accepted, game.Execute(new CancelResearch(Red, Rifle)));
        Assert.Empty(game.GetResearch(Red).Queue);
        Assert.Equal(CommandResult.NotInQueue, game.Execute(new CancelResearch(Red, Rifle)));
        game.Advance(10 * Day, Token);

        var research = game.GetResearch(Red);
        Assert.Equal([Old], Known(game));
        Assert.Equal(40, research.Technologies[1].ProgressPercent);
        Assert.Equal(6, research.Technologies[1].DaysLeft);
    }

    [Fact]
    public void Technologies_change_what_they_promise()
    {
        var game = Start(industry: 10);
        var before = (game.GetCountry(Red).Economy.DailyOutput, Division: game.Divisions.First());
        var factory = game.FactoryWork;

        Learn(game, Engine);

        var after = game.Divisions.First();
        Assert.Equal(before.DailyOutput * 120 / 100, game.GetCountry(Red).Economy.DailyOutput);
        Assert.Equal(factory / 2, game.FactoryWork);
        Assert.Equal((15, 20, 48), (after.Attack, after.Defense, after.KilometresPerDay));
        Assert.Equal((10, 20, 24), (before.Division.Attack, before.Division.Defense, before.Division.KilometresPerDay));
        Assert.Contains(new ResearchEffect(ResearchEffectKind.Speed, UnitClass.Infantry, 100), game.GetResearch(Red).Bonuses);
    }

    [Fact]
    public void Better_troops_win_against_equal_numbers()
    {
        // Both sides have the same divisions, but only one knows the laser and what leads to it.
        var world = Research("RRBB", [(Foot, 1), (Foot, 1), (Foot, 2), (Foot, 2)]);
        world = world with
        {
            Technologies = [.. world.Technologies.Select(technology => technology.Id == Engine
                ? technology with { Effects = [new(ResearchEffectKind.Attack, null, 150), new(ResearchEffectKind.Defense, null, 150)] }
                : technology)],
            Countries = [.. world.Countries.Select(country => country with { Research = new(country.Id == Red ? 1940 : 1900, []) })],
        };
        var game = new GameSimulation(world, Red);
        game.Execute(new DeclareWar(Red, Blue));
        foreach (var division in game.Divisions.Where(division => division.Owner == Red).ToArray())
        {
            game.Execute(new MoveDivision(Red, division.Id, Province(2)));
        }

        game.Advance(20 * Day, Token);

        Assert.Equal(Red, game.World.GetController(Province(2)));
    }

    [Fact]
    public void New_unit_types_need_their_technology()
    {
        var game = Start(industry: 10);
        Assert.False(game.CanRaise(Beam));
        Assert.Equal(CommandResult.NotResearched, game.Execute(new ProduceDivision(Red, Beam)));

        Learn(game, Laser);

        Assert.True(game.CanRaise(Beam));
        Assert.Equal(CommandResult.Accepted, game.Execute(new ProduceDivision(Red, Beam)));
    }

    [Fact]
    public void Old_divisions_get_the_equipment_of_their_successor()
    {
        var game = Start(industry: 40, known: 1970);
        Assert.Equal(1, game.GetCountry(Red).Economy.Outdated);

        game.Execute(new SetModernisationShare(Red, 0));
        game.Advance(30 * Day, Token);
        Assert.Equal(Foot, game.Divisions.First().Type.Id);

        // A new division takes 200 factory days, and half of the old equipment can be used again.
        Assert.Equal(CommandResult.Accepted, game.Execute(new SetModernisationShare(Red, 100)));
        game.Advance(60 * Day, Token);

        var division = game.Divisions.First();
        Assert.Equal((Beam, "1. Strahler", DivisionCondition.Full), (division.Type.Id, division.Name, division.Strength));
        Assert.Equal(0, game.GetCountry(Red).Economy.Outdated);
        Assert.Contains(game.TakeEvents(), happened => happened is DivisionModernised);
        Assert.Equal(CommandResult.InvalidValue, game.Execute(new SetModernisationShare(Red, 101)));
    }

    [Fact]
    public void Computer_countries_raise_the_newest_type()
    {
        var game = new GameSimulation(
            Research("RRRBBB", [(Foot, 2), (Foot, 2), (Foot, 2), (Foot, 3)], industry: 20, known: 1970), Red);

        game.Advance(100 * Day, Token);

        Assert.Contains(game.Divisions, division => division.Owner == Blue && division.Type.Id == Beam);
    }

    [Fact]
    public void A_saved_game_continues_exactly_like_the_running_one()
    {
        var world = Research("RRBB", [(Foot, 0), (Foot, 2)], industry: 9);
        var running = new GameSimulation(world, Red);
        running.Execute(new QueueResearch(Red, Laser));
        running.Execute(new MoveDivision(Red, new(1), Province(1)));
        running.Advance(7 * Day, Token);

        var loaded = new GameSimulation(world, running.CreateSnapshot());
        Assert.Equivalent(running.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
        running.Advance(90 * Day, Token);
        loaded.Advance(90 * Day, Token);

        Assert.Equivalent(running.CreateSnapshot(), loaded.CreateSnapshot(), strict: true);
        Assert.Contains(Engine, Known(running));
    }

    [Fact]
    public void Faster_engines_shorten_a_march_that_has_begun()
    {
        // One stage takes 111 hours, and the engine doubles the speed on the first day.
        var world = Research("RR", [(Foot, 0)], industry: 100_000, known: 1900);
        var game = new GameSimulation(world, Red);
        game.Execute(new QueueResearch(Red, Engine));
        game.Execute(new MoveDivision(Red, new(1), Province(1)));
        var hours = game.Divisions.First().StageHours;

        game.Advance(1, Token);

        var division = game.Divisions.First();
        Assert.Equal((hours + 1) / 2, division.StageHours);
        Assert.True(division.StageHoursLeft <= division.StageHours);
        Assert.NotNull(new GameSimulation(world, game.CreateSnapshot()));
    }

    [Fact]
    public void Games_from_before_research_get_what_is_usual_at_their_time()
    {
        var world = Research("R", [(Foot, 0)], known: 1928);
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();

        // Five years behind at the start, five years behind later.
        var game = new GameSimulation(
            world, snapshot with { Research = [], Time = GameTime.FromDateTime(new DateTime(1938, 6, 1)) });

        Assert.Equal([Old, Rifle], Known(game));
        Assert.True(game.GetResearch(Red).IsAutomatic);
    }

    [Fact]
    public void Only_the_countries_of_origin_can_research_a_national_technology()
    {
        var world = WithOrigin(Research("RB", industry: 4), Rifle, isNational: true, new TechnologyOrigin(Blue, 1933));
        var game = new GameSimulation(world, Red);

        Assert.Equal(CommandResult.ForeignTechnology, game.Execute(new QueueResearch(Red, Rifle)));
        game.Advance(60 * Day, Token);

        Assert.Equal([Old], Known(game));
        Assert.False(game.GetResearch(Red).Technologies[1].IsAvailable);
        Assert.False(game.GetResearch(Red).Technologies[1].IsOpen);
        Assert.True(game.GetResearch(Blue).Technologies[1].IsKnown);
        Assert.Empty(new GameSimulation(world, game.CreateSnapshot()).GetResearch(Red).Queue);
    }

    [Fact]
    public void Countries_of_origin_are_earlier_and_pay_less()
    {
        // The usual year is 1961, but red had the laser in 1933 and blue in 1950.
        var world = WithOrigin(
            Research("RB", known: 1940), Laser, isNational: false, new TechnologyOrigin(Red, 1933), new TechnologyOrigin(Blue, 1950));
        var game = new GameSimulation(world, Red);
        var (red, blue) = (game.GetResearch(Red).Technologies[3], game.GetResearch(Blue).Technologies[3]);

        Assert.Equal((1933, true), (red.Year, red.IsKnown));
        Assert.Equal((1950, false), (blue.Year, blue.IsKnown));

        world = WithOrigin(Research("R", known: 1920), Laser, isNational: false, new TechnologyOrigin(Red, 1933));
        Assert.Equal(80_000, new GameSimulation(world, Red).GetResearch(Red).Technologies[3].Price);
    }

    [Fact]
    public void Countries_choose_their_own_developments_first()
    {
        var world = WithOrigin(Research("RB", known: 1933, industry: 4), Engine, isNational: false, new TechnologyOrigin(Red, 1934));

        // Now the laser is just as old and stands before the engine.
        world = world with
        {
            Technologies = [.. world.Technologies.Take(2), world.Technologies[2] with { Id = Laser, Origins = [] }, world.Technologies[2]],
        };
        var game = new GameSimulation(world, Red);

        game.Advance(1, Token);

        Assert.Equal([Engine], game.GetResearch(Red).Queue);
        Assert.Equal([Laser], game.GetResearch(Blue).Queue);
    }

    [Theory]
    [InlineData("foreign")]
    [InlineData("unknown")]
    [InlineData("gap")]
    [InlineData("queue")]
    [InlineData("progress")]
    public void Contradicting_research_is_refused(string mistake)
    {
        var world = WithOrigin(Research("RB", [(Foot, 0)]), Rifle, isNational: mistake == "foreign", new TechnologyOrigin(Blue, 1933));
        var snapshot = new GameSimulation(world, Red).CreateSnapshot();
        var research = snapshot.Research.Single(saved => saved.Country == Red);
        research = mistake switch
        {
            "foreign" => research with { Known = [Old, Rifle] },
            "unknown" => research with { Known = [new("tech.magic")] },
            "gap" => research with { Known = [Old, Engine] },
            "queue" => research with { Queue = [Laser] },
            _ => research with { Progress = [new(Rifle, 25_001)] },
        };

        Assert.Throws<ArgumentException>(() => new GameSimulation(world, snapshot with { Research = [research] }));
    }

    private static WorldData WithOrigin(WorldData world, TechnologyId id, bool isNational, params TechnologyOrigin[] origins) => world with
    {
        Technologies = [.. world.Technologies.Select(technology => technology.Id == id
            ? technology with { Origins = origins, IsNational = isNational }
            : technology)],
    };

    private static IEnumerable<TechnologyId> Known(GameSimulation game) =>
        game.GetResearch(Red).Technologies.Where(technology => technology.IsKnown).Select(technology => technology.Id);

    private static void Learn(GameSimulation game, TechnologyId technology)
    {
        game.Execute(new QueueResearch(Red, technology));
        for (var i = 0; i < 2000 && !Known(game).Contains(technology); i++)
        {
            game.Advance(Day, Token);
        }

        Assert.Contains(technology, Known(game));
    }

    private static GameSimulation Start(int industry = 0, int known = 1920, params ResearchBranch[] strengths) =>
        new(Research("RB", [(Foot, 0)], industry, known, strengths), Red);

    private static WorldData Research(
        string map, (UnitTypeId, int)[]? divisions = null, int industry = 0, int known = 1920, params ResearchBranch[] strengths)
    {
        var world = Create(map, divisions ?? [], _ => industry);
        return world with
        {
            Countries = [.. world.Countries.Select(country => country with { Research = new ResearchProfile(known, strengths) })],
            UnitTypes =
            [
                world.UnitTypes[0] with { Successor = Beam, DivisionName = "Division", DivisionShortName = "Div." },
                world.UnitTypes[1],
                new(Beam, "Strahler", UnitSymbol.Laser, 24, 90, 90, 200, "Strahler", "Str.", 0, [], [], 300, Laser),
            ],
            Technologies =
            [
                new(Old, "Alt", "", ResearchBranch.Industry, 1910, 10, [], [], []),
                new(Rifle, "Gewehr", "", ResearchBranch.Infantry, 1933, 25, [Old], [], []),
                new(Engine, "Motor", "", ResearchBranch.Industry, 1934, 30, [Rifle],
                [
                    new(ResearchEffectKind.Attack, UnitClass.Infantry, 50),
                    new(ResearchEffectKind.Speed, null, 100),
                    new(ResearchEffectKind.Industry, null, 20),
                    new(ResearchEffectKind.Construction, null, 100),
                ], []),
                new(Laser, "Laser", "", ResearchBranch.Weapons, 1961, 100, [Engine], [], []),
            ],
        };
    }
}

using System.Text;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.Infrastructure.Tests;

public class WorldDataFileTests
{
    [Fact]
    public void Written_scenarios_read_back_unchanged()
    {
        var bytes = Write(TestWorld.Create());

        var world = WorldDataFile.Read(new MemoryStream(bytes));

        Assert.Equivalent(TestWorld.Create(), world, strict: true);
        Assert.Equal(bytes, Write(world));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public void Damaged_files_are_reported(string text) =>
        Assert.Throws<WorldDataException>(() => WorldDataFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(text))));

    [Theory]
    [InlineData("\"formatVersion\":16", "\"formatVersion\":15")]
    [InlineData("\"kind\":\"guarantee\"", "\"kind\":\"friendship\"")]
    [InlineData("\"economy\":\"rearmament\"", "\"economy\":\"chaos\"")]
    [InlineData("\"good.coal\":2", "\"coal\":2")]
    [InlineData("#ff0000", "red")]
    [InlineData("\"symbol\":\"armor\"", "\"symbol\":\"dragon\"")]
    [InlineData("\"branch\":\"weapons\"", "\"branch\":\"magic\"")]
    [InlineData("\"id\":\"province.a\"", "\"id\":\"A\"")]
    [InlineData("\"from\":\"1933-02-01\"", "\"from\":\"1.2.1933\"")]
    [InlineData("\"polygons\":[[[", "\"polygons\":[[[1,")]
    public void Wrong_values_are_reported(string original, string replacement)
    {
        var text = Encoding.UTF8.GetString(Write(TestWorld.Create()));
        Assert.Contains(original, text, StringComparison.Ordinal);

        var changed = text.Replace(original, replacement, StringComparison.Ordinal);

        Assert.Throws<WorldDataException>(() => WorldDataFile.Read(new MemoryStream(Encoding.UTF8.GetBytes(changed))));
    }

    [Fact]
    public void Colonies_and_dependent_countries_survive_the_file()
    {
        var world = TestWorld.CreateWithColony();

        var read = WorldDataFile.Read(new MemoryStream(Write(world)));

        Assert.Equivalent(world, read, strict: true);
        Assert.Null(WorldDataFile.Read(new MemoryStream(Write(TestWorld.Create()))).Colonies);
    }

    [Fact]
    public void Contradictory_colonies_and_dependencies_are_reported()
    {
        var world = TestWorld.CreateWithColony();
        var colony = world.Colonies![0];

        Assert.Contains("no known country", Report(world with { Colonies = [colony with { Country = new("country.z") }] }), StringComparison.Ordinal);
        Assert.Contains("with its capital province.d", Report(world with { Colonies = [colony with { Provinces = [TestWorld.C] }] }), StringComparison.Ordinal);
        Assert.Contains("before it succeeds", Report(world with { Colonies = [colony with { Until = colony.From }] }), StringComparison.Ordinal);
        Assert.Contains("neither own provinces", Report(world with { Colonies = [colony with { Country = TestWorld.Blue }] }), StringComparison.Ordinal);
        Assert.Contains("depends on nobody", Report(world with { Dependencies = [new(TestWorld.Red, TestWorld.Green, 0)] }), StringComparison.Ordinal);
        Assert.Contains("depends on nobody", Report(world with
        {
            Dependencies = [new(TestWorld.Blue, TestWorld.Red, 0), new(TestWorld.Red, TestWorld.Blue, 0)],
        }), StringComparison.Ordinal);

        static string Report(WorldData world) => Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(world)).Message;
    }

    [Fact]
    public void A_province_cannot_have_been_part_of_one_that_still_exists()
    {
        var world = TestWorld.Create();
        world = world with { Provinces = [.. world.Provinces.Select(province => province.Id == TestWorld.B ? province with { Formerly = TestWorld.A } : province)] };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(world)).Message;

        Assert.Contains("province.b was a part of province.a, which still exists", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Contradictions_are_reported_together()
    {
        var world = TestWorld.Create();
        var broken = world with
        {
            Countries = [world.Countries[0] with { CapitalProvince = TestWorld.A, Ai = new(101, GameTime.Start) }],
            Provinces = [.. world.Provinces, world.Provinces[0], new(new("province.x"), "X", 1, -1, 0, [new(TestWorld.Steel, 1)])],
            Geometries = [.. world.Geometries.Skip(1), new(new("province.y"), [])],
            Factory = new(0, [new(new("good.x"), 1)]),
            Goods = [world.Goods[2], .. world.Goods.Take(2)],
            Treaties =
            [
                new(TreatyKind.Alliance, TestWorld.Blue, TestWorld.Blue, new(48), new(24)),
                new(TreatyKind.Guarantee, TestWorld.Blue, new("country.z"), GameTime.Start, null),
                new(TreatyKind.Guarantee, TestWorld.Blue, new("country.z"), GameTime.Start, null),
            ],
        };

        broken = broken with
        {
            Seas =
            [
                world.Seas[0] with { Coasts = [new("province.z")] },
                world.Seas[1] with { Links = [], Shapes = [] },
            ],
            Divisions =
            [
                world.Divisions[0] with { Type = TestWorld.Ship },
                world.Divisions[3] with { Location = TestWorld.West },
            ],
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("belongs to unknown country country.red", message, StringComparison.Ordinal);
        Assert.Contains("capital province province.a does not belong to country.blue", message, StringComparison.Ordinal);
        Assert.Contains("aggression of country.blue is not between", message, StringComparison.Ordinal);
        Assert.Contains("needs two different known countries", message, StringComparison.Ordinal);
        Assert.Contains("ends before it begins", message, StringComparison.Ordinal);
        Assert.Contains("exists twice", message, StringComparison.Ordinal);
        Assert.Contains("Duplicate province province.a", message, StringComparison.Ordinal);
        Assert.Contains("province.x has no owner at the start", message, StringComparison.Ordinal);
        Assert.Contains("province.x has negative industry", message, StringComparison.Ordinal);
        Assert.Contains("ground of province.x cannot contain 1 of good.steel", message, StringComparison.Ordinal);
        Assert.Contains("recipe of good.steel cannot contain 1 of good.coal", message, StringComparison.Ordinal);
        Assert.Contains("factory cannot contain 1 of good.x", message, StringComparison.Ordinal);
        Assert.Contains("factory needs a positive cost", message, StringComparison.Ordinal);
        Assert.Contains("link from sea.west to sea.east does not lead", message, StringComparison.Ordinal);
        Assert.Contains("strait between sea.east and sea.west needs", message, StringComparison.Ordinal);
        Assert.Contains("sea.west has unknown coast province.z", message, StringComparison.Ordinal);
        Assert.Contains("sea.east has an empty or degenerate shape", message, StringComparison.Ordinal);
        Assert.Contains("Division 1 of type unit.ship cannot be in province.a", message, StringComparison.Ordinal);
        Assert.Contains("Division 4 stands in sea.west", message, StringComparison.Ordinal);
        Assert.Contains("province.a has no geometry", message, StringComparison.Ordinal);
        Assert.Contains("Geometry for unknown province province.y", message, StringComparison.Ordinal);
        Assert.Contains("province.y has an empty or degenerate shape", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Aircraft_need_a_range_an_airfield_and_successors_that_fly()
    {
        var world = TestWorld.Create();
        var wing = new UnitTypeDefinition(
            new("unit.wing"), "Jäger", UnitSymbol.Fighter, 2400, 4, 40, 200, "Jagdgeschwader", "JG", 0, [], [], Range: 500);
        var good = world with
        {
            UnitTypes = [.. world.UnitTypes, wing],
            Divisions = [.. world.Divisions, new(new(world.Divisions.Count + 1), "1. JG", "1. JG", wing.Id, TestWorld.Red, TestWorld.A)],
        };
        Assert.Equivalent(good, WorldDataFile.Read(new MemoryStream(Write(good))), strict: true);

        var message = Report(good with
        {
            UnitTypes = [.. world.UnitTypes.Select(type => type.Id == TestWorld.Foot ? type with { Range = 5 } : type), wing with { Range = 0, Successor = TestWorld.Tank }],
        });
        Assert.Contains("unit.foot needs a range if it flies, and none otherwise", message, StringComparison.Ordinal);
        Assert.Contains("unit.wing needs a range if it flies, and none otherwise", message, StringComparison.Ordinal);
        Assert.Contains("unit.wing cannot be replaced by unit.tank", message, StringComparison.Ordinal);

        message = Report(good with { Divisions = [.. world.Divisions, good.Divisions[^1] with { Location = TestWorld.West }] });
        Assert.Contains($"Division {good.Divisions.Count} of type unit.wing cannot be in sea.west", message, StringComparison.Ordinal);

        static string Report(WorldData broken) => Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;
    }

    [Fact]
    public void Mistakes_in_the_technology_tree_are_reported_together()
    {
        var world = TestWorld.Create();
        var steam = world.Technologies[0];
        var broken = world with
        {
            Technologies =
            [
                steam with { Requires = [TestWorld.Laser] },
                world.Technologies[1] with { Cost = 0, Effects = [new(ResearchEffectKind.Pack, UnitClass.Navy, 10)] },
                steam,
            ],
            UnitTypes = [.. world.UnitTypes.Select(type => type.Id == TestWorld.Beam
                ? type with { Protection = 0, Successor = TestWorld.Foot }
                : type)],
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("tech.steam requires tech.laser, which does not come before it", message, StringComparison.Ordinal);
        Assert.Contains("tech.optics needs a positive cost", message, StringComparison.Ordinal);
        Assert.Contains("tech.optics cannot have the effect", message, StringComparison.Ordinal);
        Assert.Contains("tech.steam is not in the order of the years", message, StringComparison.Ordinal);
        Assert.Contains("unit.beam requires unknown technology tech.laser", message, StringComparison.Ordinal);
        Assert.Contains("unit.beam needs a positive protection", message, StringComparison.Ordinal);
        Assert.Contains("unit.foot cannot be replaced by unit.foot", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mistakes_in_the_growth_of_the_population_are_reported_together()
    {
        var world = TestWorld.Create();
        var broken = world with
        {
            Provinces = [.. world.Provinces.Select(province => province with { Region = new("population.x") })],
            PopulationRegions =
            [
                new(TestWorld.North, "Norden", [new(1950, 10), new(1950, 20)]),
                new(TestWorld.South, "Süden", [new(1950, 10_001)]),
                new(TestWorld.South, "Süden", []),
            ],
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("province.a is in unknown population region population.x", message, StringComparison.Ordinal);
        Assert.Contains("population.north needs a growth of at most", message, StringComparison.Ordinal);
        Assert.Contains("population.south needs a growth of at most", message, StringComparison.Ordinal);
        Assert.Contains("population region", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mistakes_in_the_land_are_reported_together()
    {
        var world = TestWorld.Create();
        var broken = world with
        {
            Provinces =
            [
                world.Provinces[0] with { Terrain = new("terrain.x"), Climate = "SSM" },
                world.Provinces[1] with { Climate = "DDDDDDXDDDDD", Fortification = 11 },
                .. world.Provinces.Skip(2),
            ],
            Land = new LandDefinition(
                [new(TestWorld.Hills, "Hügel", 101, 5, 125), new(TestWorld.Open, "Ebene", 0, 0, 99)],
                [new(GroundCondition.Snow, "Schnee", 20, 130, 101), new(GroundCondition.Snow, "Schnee", 20, 130, 50)],
                [new(TestWorld.B, TestWorld.A), new(TestWorld.A, new("province.x"))],
                120,
                new FortificationDefinition(10, 7, 40, [new(new("good.x"), 1)])),
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("province.a has unknown terrain terrain.x", message, StringComparison.Ordinal);
        Assert.Contains("The climate of province.a needs", message, StringComparison.Ordinal);
        Assert.Contains("The climate of province.b needs", message, StringComparison.Ordinal);
        Assert.Contains("The fortifications of province.b have", message, StringComparison.Ordinal);
        Assert.Contains("terrain.hills needs penalties", message, StringComparison.Ordinal);
        Assert.Contains("terrain.open needs penalties", message, StringComparison.Ordinal);
        Assert.Contains("The weather Snow needs shares", message, StringComparison.Ordinal);
        Assert.Contains("The weather Snow is there several times", message, StringComparison.Ordinal);
        Assert.Equal(2, message.Split("needs two known provinces in order").Length - 1);
        Assert.Contains("Rivers and fortifications need penalties", message, StringComparison.Ordinal);
        Assert.Contains("good.x", message, StringComparison.Ordinal);
    }

    [Fact]
    public void National_technologies_need_countries_and_nobody_may_get_stuck()
    {
        var world = TestWorld.Create();
        var broken = world with
        {
            Technologies =
            [
                world.Technologies[0] with { IsNational = true },
                world.Technologies[1] with { Origins = [new(new("country.x"), 1930), new(TestWorld.Red, 1934)] },
                world.Technologies[2] with { Requires = [] },
            ],
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("tech.steam is national but comes from no country", message, StringComparison.Ordinal);
        Assert.Contains("tech.optics cannot come from country.x in 1930", message, StringComparison.Ordinal);
        Assert.Contains("tech.optics cannot come from country.red in 1934", message, StringComparison.Ordinal);
        Assert.Contains("tech.optics requires tech.steam, which is closed to some countries", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Events_and_parties_cannot_teach_tactics()
    {
        var world = TestWorld.Create();
        var parties = world.Politics!.Parties;
        var events = world.Events!.All;
        var broken = world with
        {
            Politics = world.Politics with { Parties = [parties[0] with { Effects = [new(ResearchEffectKind.Recovery, 5)] }, .. parties.Skip(1)] },
            Events = world.Events! with
            {
                All =
                [
                    events[0] with { Choices = [new("Lehren", "Klüger.", 1, [new(EventEffectKind.Improvement, 5, 10, ResearchEffectKind.Outnumbered)])] },
                    .. events.Skip(1),
                ],
            },
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains($"{parties[0].Id} has impossible values", message, StringComparison.Ordinal);
        Assert.Contains($"{events[0].Id} has an impossible effect: Improvement", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mistakes_in_the_events_are_reported_together()
    {
        var world = TestWorld.Create();
        var good = world.Events!.All.Single(entry => entry.Id == TestWorld.Visit);
        var broken = world with
        {
            Events = new EventRules(10_001, 0,
            [
                good with { Id = new("event.a"), Title = "", Text = "{partner} kommt.", Country = new("country.x"), Partner = EventPartner.None, PartnerCountry = null },
                good with { Id = new("event.b"), Until = good.From, Importance = 101, Conditions = [new(EventConditionKind.Knows)] },
                good with { Id = new("event.c"), Trigger = EventTrigger.Chance, Weight = 0, Place = EventPlace.None },
                good with
                {
                    Id = new("event.d"),
                    From = null,
                    Choices =
                    [
                        new("Zahlen", "Bezahlt.", 1, [new(EventEffectKind.Money, -1), new(EventEffectKind.Event, Next: new("event.x"))]),
                        new("Laufen", "Schneller.", 1, [new(EventEffectKind.Improvement, 5, 10, ResearchEffectKind.Speed), new(EventEffectKind.Gift, 1)]),
                    ],
                },
                good with { Id = new("event.d") },
            ]),
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        foreach (var problem in new[]
        {
            "The rules for events need a chance", "event.a has no texts", "event.a happens in an unknown country",
            "event.a speaks of another country without having one", "event.b ends before it begins", "event.b has impossible numbers",
            "event.b needs a known technology for a condition", "event.c can never happen", "event.c speaks of a province without having one",
            "event.d needs a country and a date", "event.d has no choice that is always possible", "event.d has an impossible effect: Event",
            "event.d has an impossible effect: Improvement",
        })
        {
            Assert.Contains(problem, message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Mistakes_in_the_finances_are_reported_together()
    {
        var world = TestWorld.Create();
        var broken = world with
        {
            Finance = world.Finance! with
            {
                CreditPercent = 150,
                Starts = [new(TestWorld.Red, 150, 0), new(TestWorld.Blue, 10, 1001), new(new("country.x"), 10, 0), new(TestWorld.Blue, 10, 0)],
            },
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("has to be able to borrow all its credit", message, StringComparison.Ordinal);
        Assert.Equal(3, message.Split("needs a known country and possible numbers").Length - 1);
        Assert.Contains(TestWorld.Blue.Value, message, StringComparison.Ordinal);
    }

    [Fact]
    public void Mistakes_in_domestic_politics_are_reported_together()
    {
        var world = TestWorld.Create();
        var rules = world.Politics!;
        var broken = world with
        {
            Politics = rules with
            {
                ElectionMonths = 0,
                Parties = [rules.Parties[0] with { Form = GovernmentForm.Democracy }, rules.Parties[1] with { IsRadical = true, Trend = [new(1950, 10), new(1940, 10)] }],
                Starts =
                [
                    rules.Starts[0] with { Ruling = new("party.x") },
                    rules.Starts[1] with { NextElection = new(100) },
                    rules.Starts[1] with { Support = [new(TestWorld.Order, 900), new(TestWorld.People, 200)] },
                ],
            },
        };

        var message = Assert.Throws<WorldDataException>(() => WorldDataValidator.Validate(broken)).Message;

        Assert.Contains("domestic politics have impossible numbers", message, StringComparison.Ordinal);
        Assert.Contains("nobody could form a government", message, StringComparison.Ordinal);
        Assert.Contains("needs its domestic politics exactly once", message, StringComparison.Ordinal);
        Assert.Equal(2, message.Split("has impossible values").Length - 1);
        Assert.Equal(3, message.Split("contradict themselves").Length - 1);
    }

    private static byte[] Write(WorldData world)
    {
        using var stream = new MemoryStream();
        WorldDataFile.Write(stream, world);
        return stream.ToArray();
    }
}

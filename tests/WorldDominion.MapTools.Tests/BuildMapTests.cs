using System.Security.Cryptography;
using System.Text;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.MapTools.Tests;

/// <summary>
/// Builds a small map from three modern areas: west (0-2° E) and middle (2-4° E) in AAA, east (4-6° E) in BBB.
/// The gap between middle and east is a drawing error that the build has to close.
/// </summary>
public sealed class BuildMapTests : IDisposable
{
    private const string Areas = """
        {"type":"FeatureCollection","features":[
        {"type":"Feature","properties":{"iso_3166_2":"AA-W","adm0_a3":"AAA","name_de":"Kreis West"},
         "geometry":{"type":"Polygon","coordinates":[[[0,0],[2,0],[2,2],[0,2],[0,0]]]}},
        {"type":"Feature","properties":{"iso_3166_2":"AA-M","adm0_a3":"AAA","name_de":"Mitte"},
         "geometry":{"type":"Polygon","coordinates":[[[2,0],[4,0],[4,2],[2,2],[2,0]]]}},
        {"type":"Feature","properties":{"iso_3166_2":"BB-E","adm0_a3":"BBB","name_de":"Ost"},
         "geometry":{"type":"Polygon","coordinates":[[[4,0],[6,0],[6,2],[4,2],[4.004,1],[4,0]]]}}]}
        """;

    private const string Lakes = """
        {"type":"FeatureCollection","features":[
        {"type":"Feature","properties":{},"geometry":{"type":"Polygon","coordinates":[[[0.5,0.5],[1.5,0.5],[1.5,1.5],[0.5,1.5],[0.5,0.5]]]}},
        {"type":"Feature","properties":{},"geometry":{"type":"Polygon","coordinates":[[[3,1],[3.1,1],[3.1,1.1],[3,1.1],[3,1]]]}}]}
        """;

    private const string NoOverrides = "[]";

    private const string Land = """
        {"terrains":[{"id":"terrain.plains","name":"Ebene","attackPenalty":0,"vehiclePenalty":0,"marchPercent":100},
        {"id":"terrain.hills","name":"Hügel","attackPenalty":15,"vehiclePenalty":5,"marchPercent":125}],
        "weathers":[{"ground":"snow","name":"Schnee","attackPenalty":20,"marchPercent":130,"recoveryPercent":50}],
        "riverPenalty":20,"fortification":{"mostLevels":10,"penaltyPerLevel":7,"cost":200,"materials":{"good.steel":1}},
        "fortifications":{"province.aa-w":3},"rivers":[["province.bb-e","province.aa-m"]],
        "provinces":{"province.aa-m":["terrain.hills","SDDDDDDDDDDS"],"province.aa-w":["terrain.plains","DDDDDDDDDDDD"],
        "province.bb-e":["terrain.plains","DDDDDDDDDDDD"]}}
        """;

    private const string Cut = """
        [{"country":"country.b","id":"province.corner","name":"Ecke","units":["AA-W"],"ring":[[-1,1],[1,1],[1,3],[-1,3]]}]
        """;

    private readonly TempDirectory _directory = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public void Dispose()
    {
        _directory.Dispose();
        _output.Dispose();
        _error.Dispose();
    }

    [Fact]
    public void Areas_become_provinces_of_their_historical_country()
    {
        var world = BuildAndRead(Source());

        Assert.Equal(["province.aa-m", "province.aa-w", "province.bb-e"], world.Provinces.Select(p => p.Id.Value));
        Assert.Equal(["Mitte", "West", "Ost"], world.Provinces.Select(p => p.Name));
        Assert.Equal(["country.a", "country.a", "country.b"], world.Ownerships.Select(o => o.Country.Value));

        // 2° x 2° at the equator are 222.39 km x 222.39 km, a little less on a sphere.
        Assert.InRange(world.Provinces[1].AreaSquareKilometres, 49_400, 49_460);
    }

    [Fact]
    public void Gap_between_neighbours_is_closed()
    {
        var world = BuildAndRead(Source());

        Assert.Contains("1 slivers closed", _output.ToString(), StringComparison.Ordinal);
        Assert.Equal(148_350, world.Provinces.Sum(p => p.AreaSquareKilometres), 100.0);
    }

    [Fact]
    public void Divisions_are_numbered_and_must_stand_in_their_own_country()
    {
        var division = Assert.Single(BuildAndRead(Source()).Divisions);
        Assert.Equal((1, "1. Div."), (division.Id.Value, division.ShortName));

        Assert.Equal(MapToolsCli.Failure, Build(Source(province: "province.bb-e"), "bad.json"));
        Assert.Contains("does not belong to country.a", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Industry_capitals_and_plans_reach_the_scenario()
    {
        var world = BuildAndRead(Source());

        Assert.Equal([7, 0, 0], world.Provinces.Select(province => province.Industry));

        Assert.Equal([600, 1000, 300], world.Provinces.Select(province => province.Population));
        Assert.Equal(new GoodAmount(new("good.iron"), 3), Assert.Single(world.Provinces[0].Deposits));
        Assert.Equal(EconomyMode.Rearmament, world.Countries[0].Economy);
        Assert.Equal((800, 2), (world.Factory.Cost, world.Goods.Count));

        // The capital of B lies half a degree off the coast.
        Assert.Equal(["province.aa-m", "province.bb-e"], world.Countries.Select(country => country.CapitalProvince.Value));
        Assert.Equal(new AiProfile(40, GameTime.FromDateTime(new DateTime(1937, 2, 3))), world.Countries[0].Ai);
        Assert.Equal(new AiProfile(0, world.StartTime), world.Countries[1].Ai);

        Assert.Equal(MapToolsCli.Failure, Build(Source(industry: "province.x"), "bad.json"));
        Assert.Contains("unknown provinces: province.x", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Debts_and_crises_reach_the_scenario()
    {
        var finance = BuildAndRead(Source()).Finance!;

        Assert.Equal((30, 40, 30, 120, 150, 30, 15), (finance.BaseInterest, finance.DebtInterest, finance.CrisisInterest, finance.CreditPercent, finance.BankruptcyPercent, finance.CrisisLoss, finance.CrisisChance));
        Assert.Equal([new FinanceStart(new("country.a"), 0, 0), new(new("country.b"), 50, 400)], finance.Starts);
    }

    [Fact]
    public void Movements_and_governments_reach_the_scenario()
    {
        var politics = BuildAndRead(Source()).Politics!;

        Assert.Equal((48, 20, 400, 250), (politics.ElectionMonths, politics.MostLoss, politics.UnrestLimit, politics.DemocracyLimit));
        Assert.Equal(["party.order", "party.people"], politics.Parties.Select(party => party.Id.Value));
        var order = politics.Parties[0];
        Assert.Equal((0x112233, GovernmentForm.Dictatorship, true, 30), (order.ColorRgb, order.Form, order.IsRadical, order.Aggression));
        Assert.Equal([new PartyTrend(1933, 100), new(1946, 20)], order.Trend);
        Assert.Equal([new PartyEffect(ResearchEffectKind.Industry, 5)], order.Effects);
        var start = politics.Starts[0];
        Assert.Equal((new CountryId("country.a"), GameTime.FromDateTime(new DateTime(1937, 5, 1))), (start.Country, start.NextElection!.Value));
        Assert.Equal([new PartySupport(new("party.order"), 200), new(new("party.people"), 600)], start.Support);
        Assert.Equal([new PartyName(new("party.people"), "Volkspartei")], start.Names);
        Assert.Null(politics.Starts[1].NextElection);
    }

    [Fact]
    public void Colonies_and_dependent_countries_reach_the_scenario()
    {
        var plain = BuildAndRead(Source());
        Assert.Null(plain.Colonies);
        Assert.Equal([new DependencyDefinition(new("country.b"), new("country.a"), 300)], plain.Dependencies);

        // C has no provinces, only a homeland in the east of B.
        var world = BuildAndRead(Source()
            .Replace("\"countries\":[", """
                "countries":[{"id":"country.c","name":"C","officialName":"C","government":"Republik","capital":{"name":"Cstadt","longitude":6.5,"latitude":1},"color":"#00FF00","playable":false,"population":0},
                """, StringComparison.Ordinal)
            .Replace("\"starts\":[{\"country\":\"country.b\",\"form\"", """
                "starts":[{"country":"country.c","form":"democracy","ruling":"party.people","satisfaction":500},{"country":"country.b","form"
                """, StringComparison.Ordinal)
            .Replace("\"colonies\":null", """
                "colonies":[{"country":"country.c","from":"1940-01-01","until":"1950-01-01","provinces":["province.bb-e"]}]
                """, StringComparison.Ordinal));

        var colony = Assert.Single(world.Colonies!);
        Assert.Equal((new CountryId("country.c"), GameTime.FromDateTime(new DateTime(1950, 1, 1))), (colony.Country, colony.Until));
        Assert.Equal([new ProvinceId("province.bb-e")], colony.Provinces);
        Assert.Equal("province.bb-e", world.Countries.Single(country => country.Id == colony.Country).CapitalProvince.Value);
    }

    [Fact]
    public void Events_and_forms_of_names_reach_the_scenario()
    {
        var world = BuildAndRead(Source());

        Assert.Equal([NameForm.Plain, NameForm.Feminine], world.Countries.Select(country => country.Form));
        Assert.Equal((7, 20), (world.Events!.DailyChance, world.Events.DecisionDays));
        Assert.Equal(["event.luck", "event.visit"], world.Events.All.Select(entry => entry.Id.Value));
        Assert.Equal(new EventCondition(EventConditionKind.Knows, Technology: new("tech.rifle")), Assert.Single(world.Events.All[0].Conditions));
        var visit = world.Events.All[1];
        Assert.Equal((new CountryId("country.b"), GameTime.FromDateTime(new DateTime(1936, 5, 1))), (visit.PartnerCountry!.Value, visit.From!.Value));
        Assert.Equal(new EventEffect(EventEffectKind.Improvement, 5, 30, ResearchEffectKind.Research), Assert.Single(Assert.Single(visit.Choices).Effects));
    }

    [Fact]
    public void Coasts_belong_to_the_first_sea_zone_around_them()
    {
        var world = BuildAndRead(Source());

        Assert.Equal(["sea.north", "sea.south"], world.Seas.Select(zone => zone.Id.Value));
        Assert.Equal(["province.aa-m", "province.aa-w", "province.bb-e"], world.Seas[0].Coasts.Select(coast => coast.Value));

        // The southern coast of the east lies outside of both rings. The border between west and middle is no coast.
        Assert.Equal(["province.aa-m", "province.aa-w"], world.Seas[1].Coasts.Select(coast => coast.Value));
        Assert.Equal(new SeaZoneId("sea.north"), Assert.Single(world.Seas[1].Links));
        Assert.Equal(new ProvinceId("province.aa-w"), Assert.Single(Assert.Single(world.Straits).Guards));
        Assert.Equal(new GeoPoint(10_000, -10_000), world.Seas[1].Centre);
    }

    [Fact]
    public void Every_province_gets_its_terrain_and_climate()
    {
        var world = BuildAndRead(Source());

        Assert.Equal(["terrain.hills", "terrain.plains", "terrain.plains"], world.Provinces.Select(province => province.Terrain?.Value));
        Assert.Equal(["SDDDDDDDDDDS", "DDDDDDDDDDDD", "DDDDDDDDDDDD"], world.Provinces.Select(province => province.Climate));
        Assert.Equal([0, 3, 0], world.Provinces.Select(province => province.Fortification));
        Assert.Equal(new RiverDefinition(new("province.aa-m"), new("province.bb-e")), Assert.Single(world.Land!.Rivers));
        Assert.Equal((10, 200), (world.Land.Fortification.MostLevels, world.Land.Fortification.Cost));

        // Open land everywhere is possible, but no single province may be forgotten.
        Assert.Null(BuildAndRead(Source(land: "null")).Land);
        Fails("\"province.aa-m\":[", "\"province.x\":[", "No terrain and climate for 'province.aa-m'");
        Fails("[\"province.bb-e\",", "[\"province.x\",", "The river between 'province.x' and 'province.aa-m'");
        Fails("\"province.aa-w\":3", "\"province.x\":3", "unknown province 'province.x'");

        void Fails(string original, string replacement, string message)
        {
            Assert.Equal(MapToolsCli.Failure, Build(Source(land: Land.Replace(original, replacement, StringComparison.Ordinal)), "bad.json"));
            Assert.Contains(message, _error.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Only_large_lakes_are_kept() => Assert.Single(BuildAndRead(Source()).Lakes);

    [Fact]
    public void Cut_moves_part_of_an_area_to_another_country()
    {
        var world = BuildAndRead(Source(cuts: Cut, land: "null"));

        var corner = world.Provinces.Single(p => p.Id == new ProvinceId("province.corner"));
        var rest = world.Provinces.Single(p => p.Id == new ProvinceId("province.aa-w"));
        Assert.Equal("Ecke", corner.Name);
        Assert.Equal(new CountryId("country.b"), world.Ownerships.Single(o => o.Province == corner.Id).Country);
        Assert.Equal(3.0, rest.AreaSquareKilometres / (double)corner.AreaSquareKilometres, 0.01);
    }

    [Fact]
    public void Override_joins_areas_into_one_province()
    {
        var world = BuildAndRead(Source(overrides: """
            [{"country":"country.b","id":"province.joined","name":"Zusammen","units":["AA-M","BB-E"]}]
            """, industry: "province.joined", land: "null"));

        Assert.Equal(["province.aa-w", "province.joined"], world.Provinces.Select(p => p.Id.Value));
        Assert.Equal(new CountryId("country.b"), world.Ownerships[1].Country);
    }

    [Fact]
    public void Parts_of_a_country_that_was_one_province_know_it()
    {
        var source = Source();
        Assert.All(BuildAndRead(source).Provinces, province => Assert.Null(province.Formerly));

        var world = BuildAndRead(source.Replace("\"source\":\"AAA\",\"split\":\"unit\"", "\"source\":\"AAA\",\"split\":\"unit\",\"wasOneProvince\":true", StringComparison.Ordinal));

        Assert.All(world.Provinces, province => Assert.Equal(
            world.Ownerships.Single(owner => owner.Province == province.Id).Country.Value == "country.a", province.Formerly?.Value == "province.aaa"));
    }

    [Fact]
    public void Same_input_gives_the_same_file()
    {
        Assert.Equal(MapToolsCli.Success, Build(Source(cuts: Cut, land: "null"), "one.json"));
        Assert.Equal(MapToolsCli.Success, Build(Source(cuts: Cut, land: "null"), "two.json"));

        Assert.Equal(File.ReadAllBytes(_directory.File("one.json")), File.ReadAllBytes(_directory.File("two.json")));
    }

    [Theory]
    [InlineData("checksum")]
    [InlineData("AAA")]
    [InlineData("country.missing")]
    [InlineData("province.unused")]
    public void Contradictory_input_is_rejected_and_writes_no_file(string problem)
    {
        var source = problem switch
        {
            "checksum" => Source().Replace(Hash(Areas), new string('0', 64), StringComparison.Ordinal),
            "AAA" => Source().Replace("\"source\":\"AAA\"", "\"source\":\"XXX\"", StringComparison.Ordinal),
            "country.missing" => Source(cuts: Cut.Replace("country.b", problem, StringComparison.Ordinal)),
            _ => Source(cuts: Cut.Replace("AA-W", "ZZ-1", StringComparison.Ordinal)
                .Replace("province.corner", problem, StringComparison.Ordinal)),
        };

        Assert.Equal(MapToolsCli.Failure, Build(source, "map.json"));

        Assert.Contains(problem, _error.ToString(), StringComparison.Ordinal);
        Assert.False(File.Exists(_directory.File("map.json")));
    }

    [Fact]
    public void Planned_transfers_become_later_owners()
    {
        var world = BuildAndRead(Source(transfers: """[{"province":"province.aa-w","country":"country.b","from":"1937-03-01"}]"""));

        Assert.Equal(
            [("country.a", 1936), ("country.b", 1937)],
            world.Ownerships.Where(entry => entry.Province.Value == "province.aa-w")
                .Select(entry => (entry.Country.Value, entry.ValidFrom.ToDateTime().Year)));
        Assert.Equal(MapToolsCli.Failure, Build(Source(transfers: """[{"province":"province.x","country":"country.b","from":"1937-03-01"}]"""), "x.json"));
        Assert.Contains("province.x", _error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_map_accepts_a_built_file_and_rejects_a_damaged_one()
    {
        Build(Source(), "map.json");
        var path = _directory.File("map.json");

        Assert.Equal(MapToolsCli.Success, MapToolsCli.Run(["validate-map", path], _output, _error));
        Assert.Contains("is valid: 2 countries, 3 provinces", _output.ToString(), StringComparison.Ordinal);

        File.WriteAllText(path, File.ReadAllText(path).Replace("country.b", "country.c", StringComparison.Ordinal)
            .Replace("\"id\":\"country.c\"", "\"id\":\"country.b\"", StringComparison.Ordinal));
        Assert.Equal(MapToolsCli.Failure, MapToolsCli.Run(["validate-map", path], _output, _error));
        Assert.Contains("country.c", _error.ToString(), StringComparison.Ordinal);
    }

    private static string Source(string overrides = NoOverrides, string cuts = "[]", string province = "province.aa-w", string industry = "province.aa-m", string transfers = "[]", string land = Land) => $$"""
        {"formatVersion":17,"id":"scenario.test","name":"Test","startDate":"1936-01-01",
        "source":{"name":"Areas","url":"https://example.org/a","sha256":"{{Hash(Areas)}}","license":"Public domain"},
        "lakes":{"name":"Lakes","url":"https://example.org/l","sha256":"{{Hash(Lakes)}}","license":"Public domain"},
        "countries":[
        {"id":"country.b","name":"B","officialName":"B","government":"Republik","capital":{"name":"Bstadt","longitude":6.5,"latitude":1},"color":"#0000FF","playable":false,"population":300,"form":"feminine"},
        {"id":"country.a","name":"A","officialName":"A","government":"Republik","capital":{"name":"Astadt","longitude":3,"latitude":1},"color":"#FF0000","playable":true,"population":1000,"economy":"rearmament","aggression":40,"expansionFrom":"1937-02-03"}],
        "factory":{"cost":800,"materials":{"good.steel":4} },
        "goods":[{"id":"good.iron","name":"Eisen","price":2,"work":0,"inputs":{} },{"id":"good.steel","name":"Stahl","price":0,"work":250,"inputs":{"good.iron":1} }],
        "seas":[
        {"id":"sea.north","name":"Nordmeer","centre":[1,3],"links":["sea.south"],"rings":[[[-9,1],[9,1],[9,9],[-9,9]]]},
        {"id":"sea.south","name":"Südmeer","centre":[1,-1],"links":["sea.north"],"rings":[[[-9,-9],[3.9,-9],[3.9,9],[-9,9]]]}],
        "straits":[{"first":"sea.south","second":"sea.north","guards":["province.aa-w"]}],
        "unitTypes":[{"id":"unit.foot","name":"Infanterie","symbol":"infantry","kilometresPerDay":30,"attack":12,"defense":20,"cost":900,"divisionName":"Division","divisionShortName":"Div.","soldiers":15000,"equipment":{"good.steel":3},"dailyNeeds":{},"requires":"tech.rifle" }],
        "technologies":[
            {"id":"tech.laser","name":"Laser","text":"Licht.","branch":"weapons","year":1961,"cost":900,"requires":["tech.rifle"],
             "effects":[{"kind":"attack","units":"infantry","percent":10},{"kind":"research","percent":5}]},
            {"id":"tech.rifle","name":"Gewehr","text":"Standard.","branch":"infantry","year":1898,"cost":100,"requires":[],"effects":[]}],
        "divisions":[{"name":"1. Division","shortName":"1. Div.","type":"unit.foot","country":"country.a","province":"{{province}}"}],
        "treaties":[{"kind":"alliance","first":"country.a","second":"country.b","from":"1938-01-01","until":"1939-01-01"},{"kind":"guarantee","first":"country.a","second":"country.b"}],
        "goals":[{"country":"country.b","target":"country.a","from":"1940-01-01"}],"order":{"from":"1946-01-01","greatPowers":3},
        "rules":[{"country":"country.a","source":"AAA","split":"unit"},{"country":"country.b","source":"BBB","split":"unit"}],
        "finance":{"baseInterest":30,"debtInterest":40,"crisisInterest":30,"creditPercent":120,"bankruptcyPercent":150,"crisisLoss":30,"crisisChance":15,
         "starts":[{"country":"country.b","debt":50,"crisis":400},{"country":"country.a"}]},
        "politics":{"electionMonths":48,"mostLoss":20,"unrestLimit":400,"democracyLimit":250,
         "parties":[{"id":"party.people","name":"Volk","color":"#aabbcc","form":"democracy","usualSupport":500},
          {"id":"party.order","name":"Ordnung","color":"#112233","form":"dictatorship","radical":true,"aggression":30,"usualSupport":100,
           "effects":[{"kind":"industry","percent":5}],"trend":[[1933,100],[1946,20]]}],
         "starts":[{"country":"country.b","form":"monarchy","ruling":"party.people","satisfaction":500},
          {"country":"country.a","form":"democracy","ruling":"party.people","satisfaction":560,"electionMonths":36,"nextElection":"1937-05-01",
           "support":{"party.people":600,"party.order":200},"names":{"party.people":"Volkspartei"} } ]},
        "colonies":null,"dependencies":[{"subject":"country.b","overlord":"country.a","autonomy":300}],
        "events":{"dailyChance":7,"decisionDays":20,"all":[
            {"id":"event.visit","title":"Besuch","text":"{partner} ist da.","trigger":"date","country":"country.a","partner":"named","partnerCountry":"country.b","from":"1936-05-01",
             "choices":[{"label":"Ja","news":"Ja.","weight":2,"effects":[{"kind":"improvement","amount":5,"days":30,"improves":"research"}]}]},
            {"id":"event.luck","title":"Glück","text":"Schön.","trigger":"chance","weight":3,"pauseYears":4,"conditions":[{"kind":"knows","technology":"tech.rifle"}]}]},
        "overrides":{{overrides}},"cuts":{{cuts}},"names":{},"transfers":{{transfers}},"industry":{"{{industry}}":7},"populations":{"{{industry}}":600},"populationRegions":[{"id":"population.b","name":"B","areas":["BBB"],"growth":[[1936,100]]},{"id":"population.a","name":"A","areas":["AAA"],"growth":[[1936,500],[2000,-100]]}],"land":{{land}},"deposits":{"good.iron":{"{{industry}}":3} },"exclude":[]}
        """;

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private int Build(string source, string target)
    {
        File.WriteAllText(_directory.File("source.json"), source);
        File.WriteAllText(_directory.File("areas.geojson"), Areas);
        File.WriteAllText(_directory.File("lakes.geojson"), Lakes);
        return MapToolsCli.Run(
            [
                "build-map", _directory.File("source.json"), _directory.File("areas.geojson"),
                _directory.File("lakes.geojson"), _directory.File(target),
            ],
            _output,
            _error);
    }

    private WorldData BuildAndRead(string source)
    {
        Assert.True(Build(source, "map.json") == MapToolsCli.Success, _error.ToString());
        using var stream = File.OpenRead(_directory.File("map.json"));
        return WorldDataFile.Read(stream);
    }
}

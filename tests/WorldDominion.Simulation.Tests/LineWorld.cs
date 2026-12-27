using WorldDominion.Contracts;

namespace WorldDominion.Simulation.Tests;

/// <summary>
/// A row of provinces from west to east, each 1° (111 km) wide. Every letter of the map names the country of a province,
/// so "RRBB" is two red provinces followed by two blue ones. The first province of a country is its capital.
/// There is no industry unless told otherwise, so that nobody raises new divisions in the middle of a test.
/// </summary>
internal static class LineWorld
{
    public static readonly CountryId Red = Country('R');
    public static readonly CountryId Blue = Country('B');
    public static readonly CountryId Green = Country('G');
    public static readonly UnitTypeId Foot = new("unit.foot");
    public static readonly UnitTypeId Tank = new("unit.tank");

    public static readonly UnitTypeId Ship = new("unit.ship");
    public static readonly UnitTypeId Fighter = new("unit.fighter");
    public static readonly UnitTypeId Raider = new("unit.raider");
    public static readonly UnitTypeId Bomber = new("unit.bomber");

    public static SeaZoneId Sea(int index) => new($"sea.s{index}");

    /// <summary>Adds sea zones in a row, each linked to the next one, with their harbours, and warships in them.</summary>
    public static WorldData WithSeas(this WorldData world, int[][] coasts, params (char Owner, int Zone)[] ships) => world with
    {
        Seas = [.. coasts.Select((provinces, i) => new SeaZoneDefinition(
            Sea(i),
            $"S{i}",
            new(i * 5 * GeoPoint.UnitsPerDegree, -5 * GeoPoint.UnitsPerDegree),
            [new MapPolygon(TestWorld.Square(i * 5 * GeoPoint.UnitsPerDegree, -9 * GeoPoint.UnitsPerDegree, 5 * GeoPoint.UnitsPerDegree), [])],
            [.. new[] { i - 1, i + 1 }.Where(link => link >= 0 && link < coasts.Length).Select(Sea)],
            [.. provinces.Select(Province)]))],
        UnitTypes = [.. world.UnitTypes, new(Ship, "Schiffe", UnitSymbol.Ship, 480, 20, 20, 300, "Geschwader", "Geschw.", 0, [], [])],
        Divisions =
        [
            .. world.Divisions,
            .. ships.Select((ship, i) => new DivisionDefinition(
                new(world.Divisions.Count + i + 1), $"{i + 1}. Geschwader", $"{i + 1}. Geschw.", Ship, Country(ship.Owner), Sea(ship.Zone))),
        ],
    };

    /// <summary>
    /// Adds aircraft that reach two provinces away and need no fuel. Fighters have hardly any bombs, bombers can hardly defend themselves.
    /// </summary>
    public static WorldData WithWings(this WorldData world, params (UnitTypeId Type, int Province)[] wings) => world with
    {
        UnitTypes =
        [
            .. world.UnitTypes,
            new(Fighter, "Jäger", UnitSymbol.Fighter, 2400, 4, 40, 200, "Jagdgeschwader", "JG", 0, [], [], Range: 250),
            new(Raider, "Schlachtflugzeug", UnitSymbol.AttackAircraft, 2400, 40, 5, 200, "Schlachtgeschwader", "SG", 0, [], [], Range: 250),
            new(Bomber, "Bomber", UnitSymbol.Bomber, 2400, 60, 5, 200, "Kampfgeschwader", "KG", 0, [], [], Range: 250),
        ],
        Divisions =
        [
            .. world.Divisions,
            .. wings.Select((wing, i) => new DivisionDefinition(
                new(world.Divisions.Count + i + 1), $"{i + 1}. Geschwader", $"{i + 1}. G.", wing.Type, world.Ownerships[wing.Province].Country, Province(wing.Province))),
        ],
    };

    public static CountryId Country(char letter) => new($"country.{char.ToLowerInvariant(letter)}");

    public static ProvinceId Province(int index) => new($"province.p{index}");

    /// <param name="map">One letter per province.</param>
    /// <param name="divisions">Unit type and province of each division. It belongs to the owner of the province.</param>
    /// <param name="industry">Factories per province.</param>
    /// <param name="ai">How the computer leads every country.</param>
    /// <param name="treaties">Treaties of the scenario.</param>
    public static WorldData Create(
        string map, (UnitTypeId Type, int Province)[] divisions, Func<int, int>? industry = null, AiProfile? ai = null, params TreatyDefinition[] treaties)
    {
        var provinces = Enumerable.Range(0, map.Length).ToArray();
        return new WorldData(
            "scenario.line",
            "Reihe",
            GameTime.Start,
            [.. map.Distinct().Order().Select(letter => new CountryDefinition(
                Country(letter), $"{letter}", $"{letter}", "Republik", new CapitalDefinition("Stadt", 0, 0), 0, true,
                Province(map.IndexOf(letter, StringComparison.Ordinal)), ai ?? new AiProfile(0, GameTime.Start), new ResearchProfile(0, [])))],
            [.. provinces.Select(i => new ProvinceDefinition(Province(i), $"P{i}", 1, industry?.Invoke(i) ?? 0, 100, []))],
            [.. provinces.Select(i => new ProvinceOwnership(Province(i), Country(map[i]), GameTime.Start))],
            [.. provinces.Select(i => new ProvinceGeometry(
                Province(i), [new MapPolygon(TestWorld.Square(i * GeoPoint.UnitsPerDegree, 0, GeoPoint.UnitsPerDegree), [])]))],
            [],
            [],
            [],
            new FactoryDefinition(50, []),
            [],
            [
                new(Foot, "Fußvolk", UnitSymbol.Infantry, 24, 10, 20, 100, "Fußdivision", "Fuß.Div.", 0, [], []),
                new(Tank, "Panzer", UnitSymbol.Armor, 240, 30, 15, 300, "Panzerdivision", "Pz.Div.", 0, [], []),
            ],
            [.. divisions.Select((division, i) => new DivisionDefinition(
                new(i + 1), $"{i + 1}. Division", $"{i + 1}. Div.", division.Type, Country(map[division.Province]), Province(division.Province)))],
            treaties,
            [],
            [],
            []);
    }
}

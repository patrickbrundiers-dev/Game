using WorldDominion.Contracts;

namespace WorldDominion.Testing;

/// <summary>
/// A tiny world: provinces a (0-2° E, with a hole) and b (2-4° E) side by side, c inside the hole of a, d far away.
/// </summary>
internal static class TestWorld
{
    public static readonly CountryId Red = new("country.red");
    public static readonly CountryId Blue = new("country.blue");
    public static readonly ProvinceId A = new("province.a");
    public static readonly ProvinceId B = new("province.b");
    public static readonly ProvinceId C = new("province.c");
    public static readonly ProvinceId D = new("province.d");

    public static readonly UnitTypeId Foot = new("unit.foot");
    public static readonly UnitTypeId Tank = new("unit.tank");

    public static WorldData Create() => new(
        "scenario.test",
        "Testwelt",
        GameTime.Start,
        [Country(Blue, 0x0000FF, C), Country(Red, 0xFF0000, A)],
        [new(A, "A", 100, 3), new(B, "B", 200, 0), new(C, "C", 10, 1), new(D, "D", 1000, 0)],
        [Owner(A, Red), Owner(B, Red), Owner(C, Blue), Owner(D, Blue)],
        [
            new(A, [new(Square(0, 0, 20_000), [Square(5_000, 5_000, 5_000)])]),
            new(B, [new(Square(20_000, 0, 20_000), [])]),
            new(C, [new(Square(5_000, 5_000, 5_000), [])]),
            new(D, [new(Square(-1_800_000, -50_000, 30_000), [])]),
        ],
        [new(Square(12_000, 12_000, 2_000), [])],
        [
            new(Foot, "Fußvolk", UnitSymbol.Infantry, 24, 10, 20, 30, "Fußdivision", "Fuß.Div."),
            new(Tank, "Panzer", UnitSymbol.Armor, 240, 30, 15, 60, "Panzerdivision", "Pz.Div."),
        ],
        [
            new(new(1), "1. Division", "1. Div.", Foot, Red, A),
            new(new(2), "2. Panzerdivision", "2. Pz.Div.", Tank, Red, A),
            new(new(3), "Blaue Division", "Bl. Div.", Foot, Blue, C),
        ],
        [
            new(TreatyKind.Guarantee, Red, Blue, GameTime.Start, null),
            new(TreatyKind.NonAggression, Blue, Red, new(8760), new(17520)),
        ],
        [new(Red, Blue, new(8760))]);

    public static GeoPoint[] Square(int west, int south, int size) =>
        [new(west, south), new(west + size, south), new(west + size, south + size), new(west, south + size)];

    private static CountryDefinition Country(CountryId id, int color, ProvinceId capital) =>
        new(id, id.Value, "Amtlicher Name", "Republik", new CapitalDefinition("Hauptstadt", 1.5, 1.25), color, true, capital,
            new AiProfile(0, GameTime.Start));

    private static ProvinceOwnership Owner(ProvinceId province, CountryId country) => new(province, country, GameTime.Start);
}

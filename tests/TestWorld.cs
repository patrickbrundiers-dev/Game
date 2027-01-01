using WorldDominion.Contracts;

namespace WorldDominion.Testing;

/// <summary>
/// A tiny world: provinces a (0-2° E, with a hole) and b (2-4° E) side by side, c inside the hole of a, d far away.
/// </summary>
internal static class TestWorld
{
    public static readonly CountryId Red = new("country.red");
    public static readonly CountryId Blue = new("country.blue");
    public static readonly CountryId Green = new("country.green");
    public static readonly ProvinceId A = new("province.a");
    public static readonly ProvinceId B = new("province.b");
    public static readonly ProvinceId C = new("province.c");
    public static readonly ProvinceId D = new("province.d");

    public static readonly SeaZoneId West = new("sea.west");
    public static readonly SeaZoneId East = new("sea.east");

    public static readonly GoodId Coal = new("good.coal");
    public static readonly GoodId Iron = new("good.iron");
    public static readonly GoodId Steel = new("good.steel");
    public static readonly UnitTypeId Foot = new("unit.foot");
    public static readonly UnitTypeId Beam = new("unit.beam");
    public static readonly TechnologyId Steam = new("tech.steam");
    public static readonly TechnologyId Optics = new("tech.optics");
    public static readonly TechnologyId Laser = new("tech.laser");
    public static readonly UnitTypeId Tank = new("unit.tank");
    public static readonly UnitTypeId Ship = new("unit.ship");

    public static readonly PopulationRegionId North = new("population.north");
    public static readonly PopulationRegionId South = new("population.south");
    public static readonly TerrainId Hills = new("terrain.hills");
    public static readonly TerrainId Open = new("terrain.open");

    public static readonly WorldEventId Visit = new("event.visit");
    public static readonly WorldEventId Reply = new("event.reply");
    public static readonly PartyId Order = new("party.order");
    public static readonly PartyId People = new("party.people");

    public static WorldData Create() => new(
        "scenario.test",
        "Testwelt",
        GameTime.Start,
        [Country(Blue, 0x0000FF, C) with { Form = NameForm.Feminine }, Country(Red, 0xFF0000, A) with { Economy = EconomyMode.Rearmament }],
        [
            new(A, "A", 100, 3, 500, [new(Coal, 2), new(Iron, 5)], North, Fortification: 2),
            new(B, "B", 200, 0, 40, [], Terrain: Open, Formerly: new("province.before")),
            new(C, "C", 10, 1, 0, []),
            new(D, "D", 1000, 0, 1, [new(Iron, 1)], Terrain: Hills, Climate: "SSMDDDDDDDMS"),
        ],
        [Owner(A, Red), Owner(B, Red), Owner(C, Blue), Owner(D, Blue)],
        [
            new(A, [new(Square(0, 0, 20_000), [Square(5_000, 5_000, 5_000)])]),
            new(B, [new(Square(20_000, 0, 20_000), [])]),
            new(C, [new(Square(5_000, 5_000, 5_000), [])]),
            new(D, [new(Square(-1_800_000, -50_000, 30_000), [])]),
        ],
        [new(Square(12_000, 12_000, 2_000), [])],
        [
            new(West, "Westmeer", new(-900_000, 0), [new(Square(-1_770_000, -50_000, 1_700_000), [])], [East], [A, D]),
            new(East, "Ostmeer", new(500_000, 0), [new(Square(40_000, 0, 900_000), []), new(Square(0, 20_000, 9_000), [])], [West], [B]),
        ],
        [new(East, West, [B, D])],
        new FactoryDefinition(50, [new(Steel, 4)]),
        [
            new(Iron, "Eisen", 2, 0, []),
            new(Coal, "Kohle", 1, 0, []),
            new(Steel, "Stahl", 0, 500, [new(Coal, 1), new(Iron, 2)]),
        ],
        [
            new(Beam, "Strahler", UnitSymbol.Laser, 30, 90, 80, 70, "Strahlerdivision", "Str.Div.", 100, [new(Steel, 4)], [], 250, Laser),
            new(Foot, "Fußvolk", UnitSymbol.Infantry, 24, 10, 20, 30, "Fußdivision", "Fuß.Div.", 1000, [new(Steel, 3)], [], Successor: Beam),
            new(Tank, "Panzer", UnitSymbol.Armor, 240, 30, 15, 60, "Panzerdivision", "Pz.Div.", 500, [new(Steel, 9)], [new(Coal, 1)]),
            new(Ship, "Schiffe", UnitSymbol.Ship, 480, 20, 20, 90, "Geschwader", "Geschw.", 800, [new(Steel, 20)], [new(Coal, 1)]),
        ],
        [
            new(new(1), "1. Division", "1. Div.", Foot, Red, A),
            new(new(2), "2. Panzerdivision", "2. Pz.Div.", Tank, Red, A),
            new(new(3), "Blaue Division", "Bl. Div.", Foot, Blue, C),
            new(new(4), "1. Geschwader", "1. Geschw.", Ship, Red, East),
        ],
        [
            new(TreatyKind.Guarantee, Red, Blue, GameTime.Start, null),
            new(TreatyKind.NonAggression, Blue, Red, new(8760), new(17520)),
        ],
        [new(Red, Blue, new(8760))],
        [
            new(Steam, "Dampf", "Heißes Wasser.", ResearchBranch.Industry, 1900, 100, [], [], []),
            new(Optics, "Optik", "Glas.", ResearchBranch.Weapons, 1933, 200, [Steam],
                [new(ResearchEffectKind.Defense, null, 5), new(ResearchEffectKind.Attack, UnitClass.Infantry, 10)], [new(Blue, 1931)]),
            new(Laser, "Laser", "Licht.", ResearchBranch.Weapons, 1961, 900, [Optics, Steam], [new(ResearchEffectKind.Research, null, 20)], [new(Red, 1960)], IsNational: true),
        ],
        [new(North, "Norden", [new(1933, 1500), new(1950, -20)]), new(South, "Süden", [new(2000, 0)])],
        new WorldOrder(new(8760), 2),
        new LandDefinition(
            [new(Hills, "Hügel", 15, 5, 125), new(Open, "Ebene", 0, 0, 100)],
            [new(GroundCondition.Mud, "Schlamm", 15, 170, 75), new(GroundCondition.Snow, "Schnee", 20, 130, 50)],
            [new(A, B)],
            20,
            new FortificationDefinition(10, 7, 40, [new(Steel, 2)])),
        new EventRules(3, 20,
        [
            // None of them happens in the first years, so that other tests are not disturbed.
            new(
                new("event.beam"), "Licht", "Es {leuchtet|leuchten}.", EventTrigger.Chance, null, EventPartner.None, null, EventPlace.None,
                null, null, 4, 5, 30, [new(EventConditionKind.Knows, Technology: Laser)], []),
            new(
                Reply, "Antwort", "{partner} hat geschrieben.", EventTrigger.Decision, null, EventPartner.Named, null, EventPlace.None,
                null, null, 0, 0, 20, [], [new("Lesen", "Gelesen.", 1, [])]),
            new(
                Visit, "Besuch aus {partner:dat}", "In {province} warten viele.", EventTrigger.Date, Red, EventPartner.Named, Blue, EventPlace.Capital,
                new(8760 * 7), new(8760 * 8), 0, 0, 60, [new(EventConditionKind.Peace), new(EventConditionKind.Factories, 1)],
                [
                    new("Feiern", "{country} {feiert|feiern}. Es gibt Kuchen.", 3,
                    [
                        new(EventEffectKind.Money, -10),
                        new(EventEffectKind.Improvement, 5, 90, ResearchEffectKind.Industry),
                        new(EventEffectKind.Event, Days: 7, Next: Reply),
                        new(EventEffectKind.Relation, 1, Country: Blue),
                        new(EventEffectKind.Satisfaction, 50),
                        new(EventEffectKind.Government, Party: Order, Form: GovernmentForm.Authoritarian),
                    ]),
                    new("Absagen", "Niemand kommt.", 1, []),
                ]),
        ]),
        new FinanceRules(30, 40, 30, 120, 150, 30, 0, [new(Blue, 40, 500), new(Red, 10, 0)]),
        new PoliticsRules(48, 20, 400, 250,
        [
            new(Order, "Ordnung", 0x112233, GovernmentForm.Dictatorship, true, 30, 100,
                [new(ResearchEffectKind.Industry, 5), new(ResearchEffectKind.Research, -10)], [new(1933, 100), new(1946, 20)]),
            new(People, "Volk", 0xAABBCC, GovernmentForm.Democracy, false, 0, 500, [], []),
        ],
        [
            new(Blue, GovernmentForm.Democracy, People, 560, 36, new(8760 * 7), [new(Order, 200), new(People, 600)], [new(People, "Blaue Volkspartei")]),
            new(Red, GovernmentForm.Monarchy, People, 500, 0, null, [], []),
        ]));

    /// <summary>The same world, but Green can come into being in province d of Blue, and Red depends on Blue.</summary>
    public static WorldData CreateWithColony()
    {
        var world = Create();
        return world with
        {
            Countries = [world.Countries[0], Country(Green, 0x00FF00, D) with { Playable = false }, world.Countries[1]],
            Politics = world.Politics! with
            {
                Starts = [world.Politics.Starts[0], new(Green, GovernmentForm.Democracy, People, 500, 48, null, [], []), world.Politics.Starts[1]],
            },
            Colonies = [new(Green, new(8760), new(87_600), [D])],
            Dependencies = [new(Red, Blue, 250)],
        };
    }

    public static GeoPoint[] Square(int west, int south, int size) =>
        [new(west, south), new(west + size, south), new(west + size, south + size), new(west, south + size)];

    private static CountryDefinition Country(CountryId id, int color, ProvinceId capital) =>
        new(id, id.Value, "Amtlicher Name", "Republik", new CapitalDefinition("Hauptstadt", 1.5, 1.25), color, true, capital,
            new AiProfile(0, GameTime.Start), new ResearchProfile(1930, [ResearchBranch.Armor, ResearchBranch.Navy]));

    private static ProvinceOwnership Owner(ProvinceId province, CountryId country) => new(province, country, GameTime.Start);
}

using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Application;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.Infrastructure.Tests;

public sealed class SqliteSaveGameStoreTests : IDisposable
{
    /// <summary>Older games count their hours from 1936-01-01.</summary>
    private const int HoursBeforeMove = 1064 * 24;

    private static readonly GameSnapshot Snapshot = new(
        "scenario.test",
        new GameTime(1234),
        TestWorld.Red,
        [new(TestWorld.A, TestWorld.Red), new(TestWorld.B, TestWorld.Blue, TestWorld.Red)],
        [
            new(new(1), "1. Division", "1. Div.", TestWorld.Foot, TestWorld.Red, TestWorld.A, [TestWorld.B, TestWorld.A], 17),
            new(new(4), "4. Division", "4. Div.", TestWorld.Tank, TestWorld.Blue, TestWorld.B, [], 0, 1234, 567, true, new(3)),
            new(new(5), "5. Division", "5. Div.", TestWorld.Foot, TestWorld.Red, TestWorld.West, [TestWorld.East, TestWorld.B], 30),
            new(new(6), "6. Geschwader", "6. G.", TestWorld.Foot, TestWorld.Red, TestWorld.A, [], 0, Mission: AirMission.NavalStrike),
        ],
        new(9),
        [new(TestWorld.Blue, TestWorld.Red, new(1000))],
        [
            new(new(3), TestWorld.Blue, 1, ArmyGroupOrder.Attack, TestWorld.Red),
            new(new(4), TestWorld.Red, 1, ArmyGroupOrder.None, null),
        ],
        new(5),
        [
            new(
                TestWorld.Blue, 2, EconomyMode.War, new(700), 30, 5_000_000_000, 6_000_000_000, true, 25, 7_000_000_000,
                [new(TestWorld.Tank, 5_000_000_000), new(TestWorld.Foot, 0)],
                [new(TestWorld.A, 12), new(TestWorld.B, 0, IsFortification: true)],
                [new(TestWorld.Coal, 7_000_000_000, 17, false, true), new(TestWorld.Iron, 0, 0, true, false)],
                new Spending(10, 20, 30_000, 40_000), 8_000_000_000,
                new Finances(7_000_000_000, true, new(5000), 450, 600, CrisisPolicy.Savings, new(90))),
            new(TestWorld.Red, 1, EconomyMode.Peace, null, 50, 0, 0, false, 0, 0, [], [], []),
        ],
        [
            new(TreatyKind.Alliance, new("country.a"), new("country.b"), null),
            new(TreatyKind.NonAggression, new("country.a"), new("country.b"), new(5000)),
            new(TreatyKind.Guarantee, new("country.b"), new("country.a"), null),
        ],
        [
            new(OfferKind.NonAggression, new("country.a"), new("country.c"), new(1300), new(9999)),
            new(OfferKind.ConquestPeace, new("country.c"), new("country.a"), new(1300), null),
        ],
        [new(TestWorld.A, 9), new(TestWorld.B, 0)],
        [
            new(TestWorld.Blue, false, [TestWorld.Steam], [new(TestWorld.Optics, 5_000_000_000)], [TestWorld.Optics, TestWorld.Laser]),
            new(TestWorld.Red, true, [], [], []),
        ],
        [
            new(TestWorld.Blue, TestWorld.Red, MemoryKind.Attacked, new(1000)),
            new(TestWorld.Blue, TestWorld.Red, MemoryKind.Fought, new(900)),
            new(TestWorld.Red, TestWorld.Blue, MemoryKind.Helped, new(800)),
        ],
        [new(new("country.a"), 700)],
        [new(TestWorld.A, 250)],
        [new(TestWorld.A, 9_000_000_000_000), new(TestWorld.B, 0)],
        [new(TestWorld.A, 3), new(TestWorld.C, 0)],
        [
            new(new("country.c"), TestWorld.Red, new(1500), [TestWorld.Blue, new("country.d")], [TestWorld.A, TestWorld.B]),
            new(new("country.d"), TestWorld.Blue, new(1400), [], []),
        ],
        [new(TestWorld.Blue, TestWorld.Red, 25, true, new(90_000)), new(TestWorld.Red, new("country.c"), 0, false, new(80_000))],
        new EventSnapshot(
            -5_000_000_000_000,
            [new(TestWorld.Visit, TestWorld.Red, TestWorld.Blue, TestWorld.A, new(1700)), new(TestWorld.Reply, TestWorld.Blue, null, null, new(1800))],
            [new(TestWorld.Reply, TestWorld.Red, TestWorld.Blue, new(1600)), new(TestWorld.Reply, TestWorld.Blue, TestWorld.Red, new(1500))],
            [new(TestWorld.Reply, TestWorld.Red, new(900)), new(TestWorld.Visit, TestWorld.Blue, new(800))],
            [
                new(TestWorld.Red, ResearchEffectKind.Industry, -5, new(5000), TestWorld.Visit),
                new(TestWorld.Red, ResearchEffectKind.Industry, -5, new(5000), TestWorld.Visit),
            ],
            [
                new(new(700), NewsKind.Event, 60, TestWorld.Red, TestWorld.Blue, "event.visit", 1, TestWorld.A),
                new(new(700), NewsKind.Conquest, 23, TestWorld.Blue, TestWorld.Red, Number: 4),
                new(new(600), NewsKind.Technology, 42, TestWorld.Red, null, "tech.optics"),
            ]),
        Politics:
        [
            new(
                TestWorld.Blue, GovernmentForm.Democracy, TestWorld.People, new(300), 512, 40, 1_234, DomesticPolicy.Reforms, new(20_000), new(200),
                [new(TestWorld.Order, 250), new(TestWorld.People, 750)]),
            new(
                TestWorld.Red, GovernmentForm.Dictatorship, TestWorld.Order, null, 0, 0, 0, DomesticPolicy.None, null, null,
                [new(TestWorld.Order, 1000), new(TestWorld.People, 0)]),
        ],
        Founded: [new(TestWorld.Green, new(480))],
        Dependencies: [new(TestWorld.Blue, TestWorld.Red, new(24), 321)],
        Supports: [new(TestWorld.Blue, new("country.c"), new(48), 15, 5, 640, 7_000_000_000_000, 123_456), new(TestWorld.Red, new("country.d"), new(36), 0, 20)],
        Nuclear: new(
            [new(TestWorld.Blue, 5, true, 77_000_000_000, 12, false, true, 33), new(TestWorld.Red, 3, Work: 9)],
            [new(TestWorld.A, 450), new(TestWorld.B, 1)],
            87_654),
        Wishes:
        [
            new(TestWorld.Blue, TestWorld.Red, WishKind.Landing, WishState.Granted, new(2_000), TestWorld.A, 0, new(1_800), true),
            new(TestWorld.Red, TestWorld.Blue, WishKind.Arms, WishState.Pending, new(900), null, 15),
        ]);

    private readonly TempDirectory _directory = new();
    private readonly SqliteSaveGameStore _store;

    public SqliteSaveGameStoreTests() =>
        _store = new SqliteSaveGameStore(_directory.File("saves"), NullLogger<SqliteSaveGameStore>.Instance);

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Saved_games_load_unchanged()
    {
        Save("Mein Spiel", Snapshot);

        Assert.Equivalent(Snapshot, Load("Mein Spiel"), strict: true);
    }

    [Fact]
    public void Saving_under_the_same_name_replaces_the_game()
    {
        Save("Spiel", Snapshot);
        Save("Spiel", Snapshot with { Time = new GameTime(2000) });

        Assert.Equal(new GameTime(2000), Load("Spiel").Time);
        Assert.Single(_store.List());
    }

    [Fact]
    public void Games_are_listed_with_the_newest_first()
    {
        Assert.Empty(_store.List());
        Save("CON", Snapshot);
        Save("Überfall", Snapshot);
        File.SetLastWriteTime(PathOf("CON"), new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Local));

        Assert.Equal(["Überfall", "CON"], _store.List().Select(save => save.Name));
    }

    [Fact]
    public void A_cancelled_save_keeps_the_older_game()
    {
        Save("Spiel", Snapshot);

        Assert.Throws<OperationCanceledException>(
            () => _store.Save("Spiel", Snapshot with { Time = new GameTime(2000) }, new CancellationToken(true)));

        Assert.Equal(Snapshot.Time, Load("Spiel").Time);
        Assert.Single(Directory.GetFiles(_directory.File("saves")));
    }

    [Fact]
    public void Loading_never_changes_the_file()
    {
        Save("Spiel", Snapshot);
        var before = File.ReadAllBytes(PathOf("Spiel"));

        Load("Spiel");

        Assert.Equal(before, File.ReadAllBytes(PathOf("Spiel")));
    }

    [Fact]
    public void Games_from_before_the_war_rules_continue_in_peace()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [Migration.LoadEmbeddedForSaves()[0]],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game VALUES (1, 'scenario.test', 100, 'country.red', 2);
                INSERT INTO province_owner VALUES ('province.a', 'country.red');
                INSERT INTO division VALUES (1, 'Alte Division', 'Alt', 'unit.foot', 'country.red', 'province.a', 0);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.Equal([new ProvinceOwner(TestWorld.A, TestWorld.Red, TestWorld.Red)], game.Owners);
        var division = Assert.Single(game.Divisions);
        Assert.Equal((DivisionCondition.Full, DivisionCondition.Full), (division.Strength, division.Organisation));
        Assert.Empty(game.Wars);
        Assert.Equal(new ArmyGroupId(1), game.NextArmyGroup);
    }

    [Fact]
    public void Games_from_before_the_treaties_continue_without_any()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(2)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 100, 'country.red', 1);
                INSERT INTO war VALUES ('country.blue', 'country.red');
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.Equal([new War(TestWorld.Blue, TestWorld.Red, new(100 + HoursBeforeMove))], game.Wars);
        Assert.Empty(game.Treaties);
        Assert.Empty(game.Offers);
    }

    [Fact]
    public void Games_from_before_the_economy_keep_their_queues()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(3)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 100, 'country.red', 1);
                INSERT INTO production VALUES ('country.red', 4);
                INSERT INTO production_queue VALUES ('country.red', 0, 'unit.tank', 4000), ('country.red', 1, 'unit.foot', 0);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        var economy = Assert.Single(game.Economies);
        Assert.Equal((TestWorld.Red, 4, EconomyMode.Rearmament), (economy.Country, economy.FormedDivisions, economy.Mode));
        Assert.Equal([new ProductionItem(TestWorld.Tank, 1000), new(TestWorld.Foot, 0)], economy.Queue);
        Assert.Empty(economy.Goods);
        Assert.Empty(game.Factories);
        Assert.True(game.LacksFleets);
    }

    [Fact]
    public void Games_from_before_the_new_epoch_keep_their_dates()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(5)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 48, 'country.red', 1);
                INSERT INTO treaty VALUES ('country.blue', 'country.red', 'Alliance', 72), ('country.blue', 'country.red', 'NonAggression', NULL);
                INSERT INTO offer VALUES ('country.blue', 'country.red', 'Alliance', 96, 120);
                INSERT INTO economy VALUES ('country.red', 0, 'War', 24, 50, 0, 0, 0), ('country.blue', 0, 'Peace', NULL, 50, 0, 0, 0);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.Equal("1936-01-03 00:00", game.Time.ToString());
        Assert.Equal(["1936-01-04 00:00", null], game.Treaties.Select(treaty => treaty.Until?.ToString()));
        Assert.Equal("1936-01-05 00:00 1936-01-06 00:00", $"{game.Offers[0].Expires} {game.Offers[0].Until}");
        Assert.Equal([null, "1936-01-02 00:00"], game.Economies.Select(economy => economy.ModeSince?.ToString()));
    }

    [Fact]
    public void Games_from_before_research_have_none_and_modernise_as_usual()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(6)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 48, 'country.red', 1);
                INSERT INTO economy VALUES ('country.red', 7, 'War', 24, 50, 0, 0, 0);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.Empty(game.Research);
        var economy = Assert.Single(game.Economies);
        Assert.Equal((7, 15, 0), (economy.FormedDivisions, economy.ModernisationPercent, economy.ModernisationWork));
    }

    [Fact]
    public void Games_from_before_the_aircraft_lack_them()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(8)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 48, 'country.red', 2);
                INSERT INTO division (id, name, short_name, unit_type_id, country_id, place_id, stage_hours_left)
                VALUES (1, 'Alte Division', 'Alt', 'unit.foot', 'country.red', 'province.a', 0);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.True(game.LacksAirForces);
        Assert.Empty(game.Damage);
        Assert.Equal(AirMission.Rest, Assert.Single(game.Divisions).Mission);
    }

    [Fact]
    public void Games_from_before_the_growth_do_not_tell_the_inhabitants()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(9)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 48, 'country.red', 2);
                INSERT INTO economy (country_id, formed_divisions, mode, construction_percent, money, fallen, lacks_fuel)
                VALUES ('country.red', 0, 'Peace', 50, 12, 34, 0);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.Empty(game.Populations);
        Assert.Null(game.Politics);
        Assert.Null(game.Dependencies);
        Assert.Empty(game.Founded!);
        Assert.Empty(game.Supports!);
        Assert.Null(game.Nuclear);
        Assert.Empty(game.Wishes!);
        var economy = Assert.Single(game.Economies);
        Assert.Equal((12, 34, 0, default(Spending), default(Finances)),
            (economy.Money, economy.Fallen, economy.Mourned, economy.Spending, economy.Finances));
    }

    [Fact]
    public void Games_from_before_the_fortifications_have_none_that_differ()
    {
        Directory.CreateDirectory(_directory.File("saves"));
        new SqliteDatabaseInitializer(
            PathOf("Alt"),
            [.. Migration.LoadEmbeddedForSaves().Take(10)],
            NullLogger<SqliteDatabaseInitializer>.Instance,
            SqliteDatabaseInitializer.SaveGameApplicationId).Initialize(TestContext.Current.CancellationToken);
        using (var connection = new SqliteConnection($"Data Source={PathOf("Alt")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO game (id, scenario_id, hour, player_id, next_division_id) VALUES (1, 'scenario.test', 48, 'country.red', 2);
                INSERT INTO economy (country_id, formed_divisions, mode, construction_percent, money, fallen, lacks_fuel)
                VALUES ('country.red', 0, 'Peace', 50, 12, 34, 0);
                INSERT INTO construction_queue (country_id, position, province_id, progress) VALUES ('country.red', 0, 'province.a', 5);
                """;
            command.ExecuteNonQuery();
        }

        var game = Load("Alt");

        Assert.Empty(game.Fortifications);
        Assert.Null(game.Events);
        Assert.Equal(new ConstructionItem(TestWorld.A, 5), Assert.Single(Assert.Single(game.Economies).Construction));
    }

    [Fact]
    public void Missing_and_damaged_games_are_reported()
    {
        Assert.Throws<SaveGameException>(() => Load("Nichts"));

        Save("Kaputt", Snapshot);
        File.WriteAllText(PathOf("Kaputt"), "This is not an SQLite file, but it is long enough to look like something else.");
        Assert.Throws<SaveGameException>(() => Load("Kaputt"));

        // The game database is an SQLite file of ours, but not a saved game.
        File.Delete(PathOf("Kaputt"));
        new SqliteDatabaseInitializer(PathOf("Kaputt"), NullLogger<SqliteDatabaseInitializer>.Instance)
            .Initialize(TestContext.Current.CancellationToken);
        Assert.Throws<SaveGameException>(() => Load("Kaputt"));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" Spiel")]
    [InlineData("../Spiel")]
    [InlineData("a/b")]
    [InlineData("a.b")]
    [InlineData("12345678901234567890123456789012345678901")]
    public void Unsafe_names_are_rejected(string name)
    {
        Assert.False(SaveGameName.IsValid(name));
        Assert.Throws<ArgumentException>(() => Save(name, Snapshot));
        Assert.Throws<ArgumentException>(() => Load(name));
    }

    private void Save(string name, GameSnapshot snapshot) => _store.Save(name, snapshot, TestContext.Current.CancellationToken);

    private GameSnapshot Load(string name) => _store.Load(name, TestContext.Current.CancellationToken);

    private string PathOf(string name) => Path.Combine(_directory.File("saves"), $"save-{name}.wdsave");
}

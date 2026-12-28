using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.Infrastructure.Tests;

public sealed class SqliteWorldDataStoreTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly SqliteWorldDataStore _store;

    public SqliteWorldDataStoreTests()
    {
        var path = _directory.File("game.db");
        new SqliteDatabaseInitializer(path, NullLogger<SqliteDatabaseInitializer>.Instance)
            .Initialize(TestContext.Current.CancellationToken);
        _store = new SqliteWorldDataStore(path, NullLogger<SqliteWorldDataStore>.Instance);
    }

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Imported_scenarios_load_unchanged()
    {
        Assert.True(Import(TestWorld.Create()));

        Assert.Equivalent(TestWorld.Create(), _store.Load(), strict: true);
    }

    [Fact]
    public void Colonies_and_dependent_countries_load_unchanged()
    {
        Import(TestWorld.CreateWithColony());

        Assert.Equivalent(TestWorld.CreateWithColony(), _store.Load(), strict: true);

        // Another scenario leaves nothing of them behind.
        Import(TestWorld.Create());
        Assert.Null(_store.Load()!.Colonies);
    }

    [Fact]
    public void Aircraft_keep_their_range()
    {
        var world = TestWorld.Create();
        world = world with
        {
            UnitTypes = [.. world.UnitTypes, new(
                new("unit.wing"), "Jäger", UnitSymbol.Fighter, 2400, 4, 40, 200, "Jagdgeschwader", "JG", 0, [], [], Range: 500)],
        };

        Import(world);

        Assert.Equal(500, _store.Load()!.UnitTypes.Single(type => type.IsAir).Range);
    }

    [Fact]
    public void Unchanged_files_are_not_imported_again()
    {
        Import(TestWorld.Create());

        Assert.False(Import(TestWorld.Create()));
    }

    [Fact]
    public void Changed_files_replace_the_old_data()
    {
        var world = TestWorld.Create();
        Import(world);
        var smaller = world with
        {
            Provinces = [.. world.Provinces.Take(3)],
            Ownerships = [.. world.Ownerships.Take(3)],
            Geometries = [.. world.Geometries.Take(3)],
            Seas = [world.Seas[1] with { Links = [] }],
            Straits = [],
            Divisions = [world.Divisions[0]],
        };

        Assert.True(Import(smaller));

        Assert.Equivalent(smaller, _store.Load(), strict: true);
    }

    [Fact]
    public void Damaged_files_leave_the_old_data_untouched()
    {
        Import(TestWorld.Create());

        Assert.Throws<WorldDataException>(() => _store.ImportIfChanged(
            new MemoryStream([1, 2, 3]), TestContext.Current.CancellationToken));

        Assert.Equivalent(TestWorld.Create(), _store.Load(), strict: true);
    }

    [Fact]
    public void Units_arrive_even_if_the_scenario_was_imported_before_units_existed()
    {
        var path = _directory.File("old.db");
        void Migrate(int version) => new SqliteDatabaseInitializer(
            path, [.. Migration.LoadEmbedded().Take(version)], NullLogger<SqliteDatabaseInitializer>.Instance)
            .Initialize(TestContext.Current.CancellationToken);
        using var file = new MemoryStream();
        WorldDataFile.Write(file, TestWorld.Create());
        Migrate(2);
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO metadata (key, value) VALUES ('scenario.checksum', $checksum);";
            command.Parameters.AddWithValue("$checksum", Convert.ToHexStringLower(SHA256.HashData(file.ToArray())));
            command.ExecuteNonQuery();
        }

        Migrate(Migration.LoadEmbedded().Count);
        var store = new SqliteWorldDataStore(path, NullLogger<SqliteWorldDataStore>.Instance);
        file.Position = 0;

        Assert.True(store.ImportIfChanged(file, TestContext.Current.CancellationToken));
        Assert.Equal(4, store.Load().Divisions.Count);
    }

    [Fact]
    public void Dates_survive_the_move_of_the_epoch()
    {
        var path = _directory.File("old.db");
        void Migrate(int version) => new SqliteDatabaseInitializer(
            path, [.. Migration.LoadEmbedded().Take(version)], NullLogger<SqliteDatabaseInitializer>.Instance)
            .Initialize(TestContext.Current.CancellationToken);
        Migrate(7);
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO metadata (key, value) VALUES ('scenario.start_hour', '0');
            INSERT INTO province_ownership (province_id, valid_from_hour, country_id)
            VALUES ('province.a', 0, 'country.red'), ('province.a', 25536, 'country.blue');
            INSERT INTO treaty_plan VALUES (0, 'Alliance', 'country.red', 'country.blue', 24, NULL);
            INSERT INTO war_goal VALUES (0, 'country.red', 'country.blue', 48);
            """;
        command.ExecuteNonQuery();

        Migrate(8);

        command.CommandText = """
            SELECT (SELECT value FROM metadata WHERE key = 'scenario.start_hour')
                || ' ' || (SELECT group_concat(valid_from_hour, ' ') FROM (SELECT valid_from_hour FROM province_ownership ORDER BY valid_from_hour))
                || ' ' || (SELECT from_hour FROM treaty_plan) || ' ' || (SELECT from_hour FROM war_goal);
            """;
        Assert.Equal("25536 25536 51072 25560 25584", command.ExecuteScalar());
    }

    [Fact]
    public void Loading_without_import_is_an_error() => Assert.Throws<InvalidOperationException>(() => _store.Load());

    private bool Import(WorldData world)
    {
        using var stream = new MemoryStream();
        WorldDataFile.Write(stream, world);
        stream.Position = 0;
        return _store.ImportIfChanged(stream, TestContext.Current.CancellationToken);
    }
}

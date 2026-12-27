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
    public void Loading_without_import_is_an_error() => Assert.Throws<InvalidOperationException>(() => _store.Load());

    private bool Import(WorldData world)
    {
        using var stream = new MemoryStream();
        WorldDataFile.Write(stream, world);
        stream.Position = 0;
        return _store.ImportIfChanged(stream, TestContext.Current.CancellationToken);
    }
}

using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.Infrastructure.Tests;

public sealed class SqliteDatabaseInitializerTests : IDisposable
{
    private static readonly Migration First = new(1, "0001_first", "CREATE TABLE a (id INTEGER PRIMARY KEY);");
    private static readonly Migration Second = new(2, "0002_second", "CREATE TABLE b (id INTEGER PRIMARY KEY);");

    private readonly TempDirectory _directory = new();

    private string DatabasePath => _directory.File("game.db");

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void Shipped_migrations_create_the_current_schema()
    {
        var version = new SqliteDatabaseInitializer(DatabasePath, NullLogger<SqliteDatabaseInitializer>.Instance)
            .Initialize(TestContext.Current.CancellationToken);

        Assert.Equal(Migration.LoadEmbedded().Count, version);
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM sqlite_schema WHERE name = 'metadata';"));
        Assert.Equal((long)SqliteDatabaseInitializer.ApplicationId, Scalar("PRAGMA application_id;"));
        Assert.Equal("ok", Scalar("PRAGMA integrity_check;"));
    }

    [Fact]
    public void Missing_directories_are_created()
    {
        var path = _directory.File(Path.Combine("new", "folder", "game.db"));

        Initialize(path, First);

        Assert.True(File.Exists(path));
    }

    [Fact]
    public void Initializing_twice_changes_nothing()
    {
        Initialize(DatabasePath, First);
        var appliedAt = Scalar("SELECT applied_at_utc FROM schema_migrations;");

        Assert.Equal(1, Initialize(DatabasePath, First));

        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM schema_migrations;"));
        Assert.Equal(appliedAt, Scalar("SELECT applied_at_utc FROM schema_migrations;"));
    }

    [Fact]
    public void Upgrade_applies_only_new_migrations_and_keeps_data()
    {
        Initialize(DatabasePath, First);
        Scalar("INSERT INTO a (id) VALUES (42) RETURNING id;");

        Assert.Equal(2, Initialize(DatabasePath, First, Second));

        Assert.Equal(42L, Scalar("SELECT id FROM a;"));
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM b;"));
    }

    [Fact]
    public void Failed_upgrade_leaves_the_old_schema_untouched()
    {
        Initialize(DatabasePath, First);
        var broken = new Migration(3, "0003_broken", "CREATE TABLE c (id INTEGER); THIS IS NOT SQL;");

        Assert.Throws<SqliteException>(() => Initialize(DatabasePath, First, Second, broken));

        Assert.Equal(1L, Scalar("SELECT MAX(version) FROM schema_migrations;"));
        Assert.Equal(0L, Scalar("SELECT COUNT(*) FROM sqlite_schema WHERE name IN ('b', 'c');"));
    }

    [Fact]
    public void Database_from_a_newer_game_is_rejected()
    {
        Initialize(DatabasePath, First, Second);

        Assert.Throws<DatabaseSchemaException>(() => Initialize(DatabasePath, First));
    }

    [Fact]
    public void Edited_migration_is_rejected()
    {
        Initialize(DatabasePath, First);
        var edited = First with { Sql = "CREATE TABLE a (id TEXT);" };

        Assert.Throws<DatabaseSchemaException>(() => Initialize(DatabasePath, edited));
    }

    [Fact]
    public void Foreign_sqlite_file_is_rejected_and_not_modified()
    {
        Scalar("CREATE TABLE someone_elses_data (id INTEGER); SELECT 1;");

        Assert.Throws<DatabaseSchemaException>(() => Initialize(DatabasePath, First));

        Assert.Equal(0L, Scalar("PRAGMA application_id;"));
        Assert.Equal(1L, Scalar("SELECT COUNT(*) FROM sqlite_schema;"));
    }

    [Fact]
    public void Cancelled_initialization_applies_nothing()
    {
        Assert.Throws<OperationCanceledException>(() => CreateInitializer(DatabasePath, First)
            .Initialize(new CancellationToken(canceled: true)));

        Assert.False(File.Exists(DatabasePath));
    }

    [Fact]
    public void Migrations_must_be_numbered_without_gaps() =>
        Assert.Throws<ArgumentException>(() => CreateInitializer(DatabasePath, Second));

    [Fact]
    public void Checksum_ignores_line_endings() =>
        Assert.Equal(new Migration(1, "x", "a\nb").Checksum, new Migration(1, "x", "a\r\nb").Checksum);

    private static SqliteDatabaseInitializer CreateInitializer(string path, params Migration[] migrations) =>
        new(path, migrations, NullLogger<SqliteDatabaseInitializer>.Instance);

    private static int Initialize(string path, params Migration[] migrations) =>
        CreateInitializer(path, migrations).Initialize(TestContext.Current.CancellationToken);

    private object? Scalar(string sql)
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The SQL is a constant in this file.
        command.CommandText = sql;
#pragma warning restore CA2100
        return command.ExecuteScalar();
    }
}

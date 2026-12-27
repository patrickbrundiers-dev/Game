using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using WorldDominion.Application;

namespace WorldDominion.Infrastructure.Persistence;

/// <summary>Creates and migrates a World Dominion SQLite file.</summary>
public sealed partial class SqliteDatabaseInitializer : IDatabaseInitializer
{
    /// <summary>Marks a SQLite file as ours ("WDOM" in ASCII), stored in <c>PRAGMA application_id</c>.</summary>
    public const int ApplicationId = 0x57444F4D;

    private readonly string _databasePath;
    private readonly IReadOnlyList<Migration> _migrations;
    private readonly ILogger<SqliteDatabaseInitializer> _logger;

    /// <summary>Uses the migrations that ship with the game.</summary>
    public SqliteDatabaseInitializer(string databasePath, ILogger<SqliteDatabaseInitializer> logger)
        : this(databasePath, Migration.LoadEmbedded(), logger)
    {
    }

    /// <summary>Uses an explicit list of migrations, numbered 1, 2, 3 and so on.</summary>
    public SqliteDatabaseInitializer(
        string databasePath,
        IReadOnlyList<Migration> migrations,
        ILogger<SqliteDatabaseInitializer> logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentNullException.ThrowIfNull(migrations);
        for (var i = 0; i < migrations.Count; i++)
        {
            if (migrations[i].Version != i + 1)
            {
                throw new ArgumentException(
                    $"Migration '{migrations[i].Name}' has version {migrations[i].Version}, expected {i + 1}.",
                    nameof(migrations));
            }
        }

        _databasePath = Path.GetFullPath(databasePath);
        _migrations = migrations;
        _logger = logger;
    }

    /// <inheritdoc />
    /// <exception cref="DatabaseSchemaException">
    /// The file belongs to another program, comes from a newer game version,
    /// or was built with a migration that has since been edited.
    /// </exception>
    public int Initialize(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);

        // Pooling is off so that the file is released as soon as the connection closes.
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            ForeignKeys = true,
            Pooling = false,
        }.ToString();
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        // One write transaction covers the checks and all migrations: either everything applies or nothing.
        using var transaction = connection.BeginTransaction();
        ClaimFile(connection, transaction);
        var current = VerifyHistory(connection, transaction);
        foreach (var migration in _migrations.Skip(current))
        {
            cancellationToken.ThrowIfCancellationRequested();
            Apply(connection, transaction, migration);
        }

        transaction.Commit();
        LogReady(_databasePath, current, _migrations.Count);
        return _migrations.Count;
    }

    private void ClaimFile(SqliteConnection connection, SqliteTransaction transaction)
    {
        var applicationId = QueryInt(connection, transaction, "PRAGMA application_id;");
        if (applicationId == ApplicationId)
        {
            return;
        }

        var objects = QueryInt(connection, transaction, "SELECT COUNT(*) FROM sqlite_schema;");
        if (applicationId != 0 || objects != 0)
        {
            throw new DatabaseSchemaException($"'{_databasePath}' is not a World Dominion database.");
        }

        Execute(connection, transaction, $"""
            PRAGMA application_id = {ApplicationId.ToString(CultureInfo.InvariantCulture)};
            CREATE TABLE schema_migrations (
                version        INTEGER NOT NULL PRIMARY KEY,
                name           TEXT    NOT NULL,
                checksum       TEXT    NOT NULL,
                applied_at_utc TEXT    NOT NULL
            ) STRICT;
            """);
    }

    private int VerifyHistory(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT version, name, checksum FROM schema_migrations ORDER BY version;";
        using var reader = command.ExecuteReader();

        var count = 0;
        while (reader.Read())
        {
            var version = reader.GetInt32(0);
            if (version > _migrations.Count)
            {
                throw new DatabaseSchemaException(
                    $"'{_databasePath}' has schema version {version}, but this game supports only {_migrations.Count}.");
            }

            if (version != count + 1 || reader.GetString(2) != _migrations[count].Checksum)
            {
                throw new DatabaseSchemaException(
                    $"Migration {version} ('{reader.GetString(1)}') in '{_databasePath}' does not match this game.");
            }

            count++;
        }

        return count;
    }

    private void Apply(SqliteConnection connection, SqliteTransaction transaction, Migration migration)
    {
        Execute(connection, transaction, migration.Sql);

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO schema_migrations (version, name, checksum, applied_at_utc)
            VALUES ($version, $name, $checksum, $appliedAtUtc);
            """;
        command.Parameters.AddWithValue("$version", migration.Version);
        command.Parameters.AddWithValue("$name", migration.Name);
        command.Parameters.AddWithValue("$checksum", migration.Checksum);
        command.Parameters.AddWithValue("$appliedAtUtc", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
        LogApplied(migration.Version, migration.Name);
    }

    private static int QueryInt(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [LoggerMessage(EventId = 2000, Level = LogLevel.Information,
        Message = "Database ready. Path={Path} FromVersion={FromVersion} ToVersion={ToVersion}")]
    private partial void LogReady(string path, int fromVersion, int toVersion);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Information,
        Message = "Migration applied. Version={Version} Name={Name}")]
    private partial void LogApplied(int version, string name);
}

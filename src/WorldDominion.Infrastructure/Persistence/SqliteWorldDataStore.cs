using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using WorldDominion.Application;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.Infrastructure.Persistence;

/// <summary>Keeps the scenario in an SQLite file that <see cref="SqliteDatabaseInitializer"/> has prepared.</summary>
public sealed partial class SqliteWorldDataStore(string databasePath, ILogger<SqliteWorldDataStore> logger) : IWorldDataStore
{
    private const string ChecksumKey = "scenario.checksum";
    private const string IdKey = "scenario.id";
    private const string NameKey = "scenario.name";
    private const string StartHourKey = "scenario.start_hour";

    /// <inheritdoc />
    /// <exception cref="WorldDataException">The scenario file is damaged or contradicts itself.</exception>
    public bool ImportIfChanged(Stream scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        using var buffer = new MemoryStream();
        scenario.CopyTo(buffer);
        var checksum = Convert.ToHexStringLower(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));

        using var connection = SqliteConnections.Open(databasePath);
        if (ReadMetadata(connection, ChecksumKey) == checksum)
        {
            return false;
        }

        buffer.Position = 0;
        var world = WorldDataFile.Read(buffer);
        cancellationToken.ThrowIfCancellationRequested();

        using var transaction = connection.BeginTransaction();
        foreach (var table in new[] { "lake", "province_geometry", "province_ownership", "province", "country" })
        {
            Execute(connection, transaction, $"DELETE FROM {table};", []);
        }

        InsertAll(connection, transaction, world, cancellationToken);
        WriteMetadata(connection, transaction, IdKey, world.ScenarioId);
        WriteMetadata(connection, transaction, NameKey, world.Name);
        WriteMetadata(connection, transaction, StartHourKey, world.StartTime.HoursSinceStart.ToString(CultureInfo.InvariantCulture));
        WriteMetadata(connection, transaction, ChecksumKey, checksum);
        transaction.Commit();
        LogImported(world.ScenarioId, world.Countries.Count, world.Provinces.Count);
        return true;
    }

    /// <inheritdoc />
    public WorldData Load()
    {
        using var connection = SqliteConnections.Open(databasePath);
        var id = ReadMetadata(connection, IdKey)
            ?? throw new InvalidOperationException("No scenario has been imported yet.");
        return new WorldData(
            id,
            ReadMetadata(connection, NameKey)!,
            new GameTime(long.Parse(ReadMetadata(connection, StartHourKey)!, CultureInfo.InvariantCulture)),
            Query(
                connection,
                """
                SELECT id, name, official_name, government, capital_name, capital_longitude, capital_latitude, color_rgb, playable
                FROM country ORDER BY id;
                """,
                row => new CountryDefinition(
                    new(row.GetString(0)),
                    row.GetString(1),
                    row.GetString(2),
                    row.GetString(3),
                    new CapitalDefinition(row.GetString(4), row.GetDouble(5), row.GetDouble(6)),
                    row.GetInt32(7),
                    row.GetBoolean(8))),
            Query(
                connection,
                "SELECT id, name, area_km2 FROM province ORDER BY id;",
                row => new ProvinceDefinition(new(row.GetString(0)), row.GetString(1), row.GetInt32(2))),
            Query(
                connection,
                "SELECT province_id, country_id, valid_from_hour FROM province_ownership ORDER BY province_id, valid_from_hour;",
                row => new ProvinceOwnership(new(row.GetString(0)), new(row.GetString(1)), new GameTime(row.GetInt64(2)))),
            Query(
                connection,
                "SELECT province_id, polygons FROM province_geometry ORDER BY province_id;",
                row => new ProvinceGeometry(new(row.GetString(0)), PolygonBlob.Read(row.GetFieldValue<byte[]>(1)))),
            [.. Query(connection, "SELECT polygons FROM lake ORDER BY id;", row => PolygonBlob.Read(row.GetFieldValue<byte[]>(0)))
                .SelectMany(polygons => polygons)]);
    }

    private static void InsertAll(
        SqliteConnection connection, SqliteTransaction transaction, WorldData world, CancellationToken cancellationToken)
    {
        foreach (var country in world.Countries)
        {
            Execute(
                connection,
                transaction,
                "INSERT INTO country VALUES ($0, $1, $2, $3, $4, $5, $6, $7, $8);",
                [
                    country.Id.Value, country.Name, country.OfficialName, country.Government,
                    country.Capital.Name, country.Capital.Longitude, country.Capital.Latitude,
                    country.ColorRgb, country.Playable ? 1 : 0,
                ]);
        }

        foreach (var province in world.Provinces)
        {
            Execute(
                connection,
                transaction,
                "INSERT INTO province VALUES ($0, $1, $2);",
                [province.Id.Value, province.Name, province.AreaSquareKilometres]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        foreach (var entry in world.Ownerships)
        {
            Execute(
                connection,
                transaction,
                "INSERT INTO province_ownership (province_id, valid_from_hour, country_id) VALUES ($0, $1, $2);",
                [entry.Province.Value, entry.ValidFrom.HoursSinceStart, entry.Country.Value]);
        }

        foreach (var geometry in world.Geometries)
        {
            Execute(
                connection,
                transaction,
                "INSERT INTO province_geometry VALUES ($0, $1);",
                [geometry.Province.Value, PolygonBlob.Write(geometry.Polygons)]);
        }

        cancellationToken.ThrowIfCancellationRequested();
        for (var i = 0; i < world.Lakes.Count; i++)
        {
            Execute(connection, transaction, "INSERT INTO lake VALUES ($0, $1);", [i, PolygonBlob.Write([world.Lakes[i]])]);
        }
    }

    private static string? ReadMetadata(SqliteConnection connection, string key)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM metadata WHERE key = $key;";
        command.Parameters.AddWithValue("$key", key);
        return (string?)command.ExecuteScalar();
    }

    private static void WriteMetadata(SqliteConnection connection, SqliteTransaction transaction, string key, string value) =>
        Execute(connection, transaction, "INSERT OR REPLACE INTO metadata (key, value) VALUES ($0, $1);", [key, value]);

    /// <summary>Runs a statement whose SQL text is fixed in this class. All values are passed as parameters $0, $1 and so on.</summary>
    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql, object[] values)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        for (var i = 0; i < values.Length; i++)
        {
            command.Parameters.AddWithValue(string.Create(CultureInfo.InvariantCulture, $"${i}"), values[i]);
        }

        command.ExecuteNonQuery();
    }

    private static List<T> Query<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> read)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    [LoggerMessage(EventId = 2002, Level = LogLevel.Information,
        Message = "Scenario imported. Id={Id} Countries={Countries} Provinces={Provinces}")]
    private partial void LogImported(string id, int countries, int provinces);
}

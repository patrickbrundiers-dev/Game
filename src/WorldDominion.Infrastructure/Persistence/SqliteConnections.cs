using System.Globalization;
using Microsoft.Data.Sqlite;

namespace WorldDominion.Infrastructure.Persistence;

internal static class SqliteConnections
{
    /// <summary>Opens the file with foreign keys on. Without pooling it is released as soon as the connection closes.</summary>
    public static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            Pooling = false,
        }.ToString());
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Runs a statement once per row. The SQL text is fixed in the calling class, all values are passed as parameters $0, $1 and so on.
    /// </summary>
    public static void Execute(
        SqliteConnection connection, SqliteTransaction transaction, string sql, params IEnumerable<object[]> rows)
    {
        // One prepared command for all rows is several times faster than one command per row.
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var values in rows)
        {
            for (var i = 0; i < values.Length; i++)
            {
                if (command.Parameters.Count == i)
                {
                    command.Parameters.AddWithValue(string.Create(CultureInfo.InvariantCulture, $"${i}"), values[i]);
                }
                else
                {
                    command.Parameters[i].Value = values[i];
                }
            }

            command.ExecuteNonQuery();
        }
    }

    /// <summary>Reads all rows.</summary>
    public static List<T> Query<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> read)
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
}

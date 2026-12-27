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
}

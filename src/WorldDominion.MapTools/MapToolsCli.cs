using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Infrastructure.Persistence;

namespace WorldDominion.MapTools;

/// <summary>Command line for preparing game data. Map import commands follow in M1.</summary>
public static class MapToolsCli
{
    public const int Success = 0;
    public const int Failure = 1;
    public const int UsageError = 2;

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is not ["init-db", var path])
        {
            error.WriteLine("Usage: WorldDominion.MapTools init-db <path>");
            return UsageError;
        }

        try
        {
            var initializer = new SqliteDatabaseInitializer(path, NullLogger<SqliteDatabaseInitializer>.Instance);
            var version = initializer.Initialize();
            output.WriteLine($"Database '{path}' is ready at schema version {version}.");
            return Success;
        }
        catch (Exception exception) when (exception
            is DatabaseSchemaException or SqliteException or IOException or UnauthorizedAccessException)
        {
            error.WriteLine($"Error: {exception.Message}");
            return Failure;
        }
    }
}

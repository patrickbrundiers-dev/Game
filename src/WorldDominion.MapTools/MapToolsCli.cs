using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Infrastructure.Persistence;
using WorldDominion.Infrastructure.Scenarios;
using WorldDominion.MapTools.Building;

namespace WorldDominion.MapTools;

/// <summary>Command line for preparing and checking game data.</summary>
public static class MapToolsCli
{
    public const int Success = 0;
    public const int Failure = 1;
    public const int UsageError = 2;

    private const string Usage = """
        Usage: WorldDominion.MapTools <command>
          init-db <database>                          Create or migrate a database
          build-map <source> <areas> <lakes> <output> Build a scenario file from its source and two GeoJSON files
          validate-map <scenario>                     Check a scenario file
        """;

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);
        try
        {
            switch (args)
            {
                case ["init-db", var path]:
                    InitDatabase(path, output);
                    return Success;
                case ["build-map", var source, var areas, var lakes, var target]:
                    BuildMap(source, areas, lakes, target, output);
                    return Success;
                case ["validate-map", var path]:
                    ValidateMap(path, output);
                    return Success;
                default:
                    error.WriteLine(Usage);
                    return UsageError;
            }
        }
        catch (Exception exception) when (exception
            is DatabaseSchemaException or SqliteException or IOException or UnauthorizedAccessException
            or MapBuildException or WorldDataException or JsonException)
        {
            error.WriteLine($"Error: {exception.Message}");
            return Failure;
        }
    }

    private static void InitDatabase(string path, TextWriter output)
    {
        var version = new SqliteDatabaseInitializer(path, NullLogger<SqliteDatabaseInitializer>.Instance).Initialize();
        output.WriteLine($"Database '{path}' is ready at schema version {version}.");
    }

    private static void BuildMap(string source, string areas, string lakes, string target, TextWriter output)
    {
        using var sourceStream = File.OpenRead(source);
        using var areaStream = File.OpenRead(areas);
        using var lakeStream = File.OpenRead(lakes);
        var world = MapBuilder.Build(sourceStream, areaStream, lakeStream, output);

        // Written to memory first, so that a failure never leaves a half-written file behind.
        using var buffer = new MemoryStream();
        WorldDataFile.Write(buffer, world);
        File.WriteAllBytes(target, buffer.ToArray());
        output.WriteLine($"'{target}': {world.Countries.Count} countries, {world.Provinces.Count} provinces, "
            + $"{buffer.Length / 1024} KiB.");
    }

    private static void ValidateMap(string path, TextWriter output)
    {
        using var stream = File.OpenRead(path);
        var world = WorldDataFile.Read(stream);
        output.WriteLine($"'{path}' is valid: {world.Countries.Count} countries, {world.Provinces.Count} provinces.");
    }
}

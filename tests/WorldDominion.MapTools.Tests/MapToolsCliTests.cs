using WorldDominion.MapTools;

namespace WorldDominion.MapTools.Tests;

public sealed class MapToolsCliTests : IDisposable
{
    private readonly TempDirectory _directory = new();
    private readonly StringWriter _output = new();
    private readonly StringWriter _error = new();

    public void Dispose()
    {
        _directory.Dispose();
        _output.Dispose();
        _error.Dispose();
    }

    [Fact]
    public void Init_db_creates_a_database()
    {
        var path = _directory.File("static.db");

        Assert.Equal(MapToolsCli.Success, MapToolsCli.Run(["init-db", path], _output, _error));

        Assert.True(File.Exists(path));
        Assert.Contains("schema version", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Unusable_file_is_reported_as_failure()
    {
        var path = _directory.File("notes.txt");
        File.WriteAllText(path, "This is a text file and certainly not an SQLite database.");

        Assert.Equal(MapToolsCli.Failure, MapToolsCli.Run(["init-db", path], _output, _error));

        Assert.StartsWith("Error:", _error.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData]
    [InlineData("init-db")]
    [InlineData("unknown", "x")]
    public void Wrong_arguments_print_the_usage(params string[] args)
    {
        Assert.Equal(MapToolsCli.UsageError, MapToolsCli.Run(args, _output, _error));

        Assert.StartsWith("Usage:", _error.ToString(), StringComparison.Ordinal);
    }
}

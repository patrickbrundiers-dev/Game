using BenchmarkDotNet.Attributes;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Infrastructure.Persistence;
using WorldDominion.Infrastructure.Scenarios;

namespace WorldDominion.Benchmarks;

/// <summary>Reading, importing and loading the shipped scenario.</summary>
[MemoryDiagnoser]
public class StorageBenchmarks
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"wd-bench-{Guid.NewGuid():N}");
    private byte[] _scenario = [];
    private int _run;

    [GlobalSetup]
    public void Setup()
    {
        Directory.CreateDirectory(_directory);
        _scenario = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "world-1933.json"));
        Import(Loaded);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_directory, true);
    }

    [Benchmark]
    public object ReadAndValidateFile() => WorldDataFile.Read(new MemoryStream(_scenario));

    [Benchmark]
    public bool ImportIntoNewDatabase() => Import(Path.Combine(_directory, $"{_run++}.db"));

    [Benchmark]
    public object LoadFromDatabase() => Store(Loaded).Load();

    private string Loaded => Path.Combine(_directory, "loaded.db");

    private static SqliteWorldDataStore Store(string path) => new(path, NullLogger<SqliteWorldDataStore>.Instance);

    private bool Import(string path)
    {
        new SqliteDatabaseInitializer(path, NullLogger<SqliteDatabaseInitializer>.Instance).Initialize();
        return Store(path).ImportIfChanged(new MemoryStream(_scenario));
    }
}

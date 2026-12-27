using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.Logging.Abstractions;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Persistence;
using WorldDominion.Simulation;

namespace WorldDominion.Benchmarks;

/// <summary>2,000 marching divisions in a world of 12,960 provinces.</summary>
[MemoryDiagnoser]
public class SimulationBenchmarks
{
    private const int Divisions = 2000;
    private const int HoursPerDay = 24;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"wd-bench-{Guid.NewGuid():N}");
    private WorldData _world = null!;
    private GameSimulation _game = null!;
    private SqliteSaveGameStore _saves = null!;
    private ProvinceId[] _targets = [];
    private int _next;

    [GlobalSetup]
    public void Setup()
    {
        _world = GridWorld.CreateWorld(Divisions);
        _targets = [new("province.x0-y0"), new("province.x90-y35")];
        _game = new GameSimulation(_world, _world.Countries[0].Id);
        _saves = new SqliteSaveGameStore(_directory, NullLogger<SqliteSaveGameStore>.Instance);

        // Several years of marching, so that nobody arrives during the measurement.
        foreach (var division in _world.Divisions)
        {
            Order(division.Id, _targets[0]);
        }

        _saves.Save("loaded", _game.CreateSnapshot());
    }

    [GlobalCleanup]
    public void Cleanup() => Directory.Delete(_directory, true);

    [Benchmark(OperationsPerInvoke = HoursPerDay)]
    public int Tick() => _game.Advance(HoursPerDay);

    [Benchmark]
    public CommandResult OrderAcrossTheMap() => Order(new DivisionId(Divisions), _targets[++_next % 2]);

    [Benchmark]
    public int DescribeAllDivisions() => _game.Divisions.Sum(division => division.HoursToTarget);

    [Benchmark]
    public object CreateGame() => new GameSimulation(_world, _world.Countries[0].Id);

    [Benchmark]
    public void Save() => _saves.Save("saved", _game.CreateSnapshot());

    [Benchmark]
    public object Load() => new GameSimulation(_world, _saves.Load("loaded"));

    private CommandResult Order(DivisionId division, ProvinceId target) =>
        _game.Execute(new MoveDivision(_world.Countries[0].Id, division, target));
}

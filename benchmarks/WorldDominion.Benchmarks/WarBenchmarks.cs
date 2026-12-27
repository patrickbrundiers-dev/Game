using BenchmarkDotNet.Attributes;
using WorldDominion.Contracts;
using WorldDominion.Infrastructure.Scenarios;
using WorldDominion.Simulation;

namespace WorldDominion.Benchmarks;

/// <summary>The shipped world at the first war the computer starts after 1937.</summary>
[MemoryDiagnoser]
public class WarBenchmarks
{
    private const int Days = 30;
    private const int HoursPerDay = 24;

    private WorldData _world = null!;
    private GameSnapshot _start = null!;
    private GameSimulation _game = null!;

    [GlobalSetup]
    public void Setup()
    {
        using var stream = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "world-1933.json"));
        _world = WorldDataFile.Read(stream);
        var game = new GameSimulation(_world, new CountryId("country.poland"));
        var earliest = GameTime.FromDateTime(new DateTime(1938, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var latest = GameTime.FromDateTime(new DateTime(1940, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        while (game.CurrentTime < earliest || game.CreateSnapshot().Wars.Count == 0)
        {
            game.Advance(HoursPerDay);
            if (game.CurrentTime > latest)
            {
                throw new InvalidOperationException("The benchmark needs a war.");
            }
        }

        _start = game.CreateSnapshot();
        Console.WriteLine($"// War since {game.CurrentTime}: {string.Join(", ", _start.Wars)}");
    }

    [IterationSetup]
    public void Restart() => _game = new GameSimulation(_world, _start);

    /// <summary>One day of all rules, including the decisions of 76 countries.</summary>
    [Benchmark(OperationsPerInvoke = Days)]
    public int Day() => _game.Advance(Days * HoursPerDay);

    /// <summary>What all countries think of the player, with reasons. The diplomacy page asks for it after every update.</summary>
    [Benchmark]
    public int DescribeRelations() => _game.GetRelationsTo(_game.Player).Count;

    /// <summary>What the client asks for after every update.</summary>
    [Benchmark]
    public int DescribeAllDivisions() => _game.Divisions.Sum(division => division.HoursToTarget);
}

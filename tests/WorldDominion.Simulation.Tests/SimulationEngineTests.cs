using WorldDominion.Contracts;
using WorldDominion.Simulation;

namespace WorldDominion.Simulation.Tests;

public class SimulationEngineTests
{
    [Fact]
    public void Advance_moves_time_by_one_hour_per_tick()
    {
        var engine = new SimulationEngine(GameTime.Start, []);

        Assert.Equal(48, engine.Advance(48, TestContext.Current.CancellationToken));

        Assert.Equal("1933-02-03 00:00", engine.CurrentTime.ToString());
    }

    [Fact]
    public void Systems_run_in_registration_order_with_the_current_hour()
    {
        var log = new List<string>();
        var engine = new SimulationEngine(GameTime.Start, [new Recorder("a", log), new Recorder("b", log)]);

        engine.Advance(2, TestContext.Current.CancellationToken);

        Assert.Equal(["a0", "b0", "a1", "b1"], log);
    }

    [Fact]
    public void Same_ticks_give_the_same_result_however_they_are_split()
    {
        var atOnce = new HashingSystem();
        var split = new HashingSystem();
        var first = new SimulationEngine(GameTime.Start, [atOnce]);
        var second = new SimulationEngine(GameTime.Start, [split]);

        first.Advance(1000, TestContext.Current.CancellationToken);
        foreach (var ticks in new[] { 1, 0, 299, 700 })
        {
            second.Advance(ticks, TestContext.Current.CancellationToken);
        }

        Assert.Equal(first.CurrentTime, second.CurrentTime);
        Assert.Equal(atOnce.Hash, split.Hash);
    }

    [Fact]
    public void Advance_stops_at_the_end_of_the_campaign()
    {
        var engine = new SimulationEngine(new GameTime(GameTime.End.HoursSinceStart - 3), []);

        Assert.Equal(3, engine.Advance(int.MaxValue, TestContext.Current.CancellationToken));
        Assert.Equal(0, engine.Advance(1, TestContext.Current.CancellationToken));
        Assert.Equal(GameTime.End, engine.CurrentTime);
    }

    [Fact]
    public void Cancellation_takes_effect_between_ticks()
    {
        using var source = new CancellationTokenSource();
        var log = new List<string>();
        var engine = new SimulationEngine(
            GameTime.Start,
            [new CancelAt(2, source), new Recorder("after", log)]);

        Assert.Throws<OperationCanceledException>(() => engine.Advance(10, source.Token));

        // The tick that requested the cancellation still finished completely.
        Assert.Equal(["after0", "after1", "after2"], log);
        Assert.Equal(new GameTime(3), engine.CurrentTime);
    }

    [Fact]
    public void Negative_ticks_are_rejected() =>
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SimulationEngine(GameTime.Start, []).Advance(-1, TestContext.Current.CancellationToken));

    private sealed class Recorder(string name, List<string> log) : ISimulationSystem
    {
        public void Tick(GameTime time) => log.Add($"{name}{time.HoursSinceStart}");
    }

    private sealed class CancelAt(long hour, CancellationTokenSource source) : ISimulationSystem
    {
        public void Tick(GameTime time)
        {
            if (time.HoursSinceStart == hour)
            {
                source.Cancel();
            }
        }
    }

    private sealed class HashingSystem : ISimulationSystem
    {
        public ulong Hash { get; private set; } = 14695981039346656037;

        public void Tick(GameTime time) => Hash = unchecked((Hash ^ (ulong)time.HoursSinceStart) * 1099511628211);
    }
}

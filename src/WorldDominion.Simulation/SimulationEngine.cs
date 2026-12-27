using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Advances game time in fixed one-hour ticks and calls every system in a fixed order.
/// It knows nothing about real time, rendering or storage. Not thread-safe.
/// </summary>
public sealed class SimulationEngine
{
    private readonly ISimulationSystem[] _systems;

    /// <summary>Creates an engine. Systems run in the order given here.</summary>
    public SimulationEngine(GameTime startTime, IEnumerable<ISimulationSystem> systems)
    {
        ArgumentNullException.ThrowIfNull(systems);
        CurrentTime = startTime;
        _systems = [.. systems];
    }

    /// <summary>The hour that the next tick will simulate.</summary>
    public GameTime CurrentTime { get; private set; }

    /// <summary>
    /// Runs up to <paramref name="ticks"/> ticks and stops early at <see cref="GameTime.End"/>.
    /// Cancellation takes effect between ticks, so a tick is never left half done.
    /// </summary>
    /// <returns>The number of ticks that ran.</returns>
    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public int Advance(int ticks, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);

        var completed = 0;
        while (completed < ticks && CurrentTime < GameTime.End)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var system in _systems)
            {
                system.Tick(CurrentTime);
            }

            CurrentTime = new GameTime(CurrentTime.HoursSinceStart + 1);
            completed++;
        }

        return completed;
    }
}

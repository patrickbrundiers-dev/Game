using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// One part of the game rules, called once per tick. Implementations must be deterministic:
/// the same starting state and the same ticks always give the same result.
/// </summary>
public interface ISimulationSystem
{
    /// <summary>Applies the rules for the hour that begins at <paramref name="time"/>.</summary>
    void Tick(GameTime time);
}

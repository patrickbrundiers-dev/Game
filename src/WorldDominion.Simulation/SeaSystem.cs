using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Finds out every hour who controls the sea, and lets warships attack enemy transports.</summary>
internal sealed class SeaSystem(GameState state) : ISimulationSystem
{
    /// <summary>Strength that transports lose per hour if nobody protects them. Crossing one hostile zone costs about a third.</summary>
    private const int LossPerHour = DivisionCondition.Full / 150;

    /// <summary>Below this strength a transport is lost.</summary>
    private const int LeastStrength = DivisionCondition.Full / 20;

    private readonly List<Division> _hunted = [];

    public void Tick(GameTime time)
    {
        state.UpdateSeas();
        if (!state.Relations.HasWars)
        {
            return;
        }

        _hunted.Clear();
        _hunted.AddRange(state.Divisions.Where(division => state.IsAtSea(division)
            && (state.Seas.BlockedFor(state.World.IndexOf(division.Owner)) & (1UL << state.Graph.ToZone(division.Location))) != 0));
        foreach (var division in _hunted)
        {
            var (own, enemies) = state.Seas.PowersIn(state.Graph.ToZone(division.Location), division.Owner);
            if (enemies <= own)
            {
                continue;
            }

            division.Strength -= (int)Math.Max(1, LossPerHour * (enemies - own) / enemies);
            if (division.Strength < LeastStrength)
            {
                state.Destroy(division);
            }
        }
    }
}

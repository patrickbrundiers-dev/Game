using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Moves marching divisions, one hour per tick, in the order of their numbers. Defenders must be beaten first.</summary>
internal sealed class MovementSystem(GameState state) : ISimulationSystem
{
    private readonly List<Division> _marching = [];

    public void Tick(GameTime time)
    {
        // Taken before the loop, because surrounded divisions disappear during it.
        _marching.Clear();
        _marching.AddRange(state.Divisions.Where(division => division.Path.Count > 0));
        foreach (var division in _marching)
        {
            March(division);
        }
    }

    private void March(Division division)
    {
        var next = division.Path.Peek();
        if ((!division.IsRetreating && state.IsDefended(next, division.Owner)) || --division.StageHoursLeft > 0)
        {
            return;
        }

        if (!CanGoTo(division, next))
        {
            Halt(division);
            return;
        }

        division.Path.Dequeue();
        state.Relocate(division, next);
        if (division.Path.Count == 0)
        {
            division.IsRetreating = false;
            state.Report(new DivisionArrived(state.Now, division.Id, state.World.Provinces[next].Id));
        }
        else if (state.MayEnter(division.Owner, division.Path.Peek()))
        {
            division.StageHoursLeft = state.StageHours(division);
        }
        else
        {
            Halt(division);
        }
    }

    private bool CanGoTo(Division division, int province) => division.IsRetreating
        ? state.World.GetController(province) == division.Owner
        : state.MayEnter(division.Owner, province);

    private void Halt(Division division)
    {
        // If the way out was cut off, look for another one.
        if (division.IsRetreating && state.World.GetController(division.Location) != division.Owner)
        {
            state.Retreat(division);
            return;
        }

        GameState.Stop(division);
        state.Report(new DivisionHalted(state.Now, division.Id, state.World.Provinces[division.Location].Id));
    }
}

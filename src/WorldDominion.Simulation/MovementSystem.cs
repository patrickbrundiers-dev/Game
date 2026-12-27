using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>Moves marching divisions, one hour per tick, in the order of their numbers.</summary>
internal sealed class MovementSystem(
    WorldState world, ProvinceGraph graph, SortedDictionary<DivisionId, Division> divisions, List<GameEvent> events)
    : ISimulationSystem
{
    public void Tick(GameTime time)
    {
        foreach (var division in divisions.Values)
        {
            if (division.Path.Count == 0 || --division.StageHoursLeft > 0)
            {
                continue;
            }

            // The tick covers the whole hour, so the result is visible at its end.
            var now = time < GameTime.End ? new GameTime(time.HoursSinceStart + 1) : time;
            if (!MayEnter(division.Owner, division.Path.Peek()))
            {
                Halt(division, now);
                continue;
            }

            division.Location = division.Path.Dequeue();
            if (division.Path.Count == 0)
            {
                events.Add(new DivisionArrived(now, division.Id, world.Provinces[division.Location].Id));
            }
            else if (MayEnter(division.Owner, division.Path.Peek()))
            {
                division.StageHoursLeft = division.HoursFor(graph.GetDistance(division.Location, division.Path.Peek()));
            }
            else
            {
                Halt(division, now);
            }
        }
    }

    /// <summary>Until there is war and diplomacy, troops stay in their own country.</summary>
    public bool MayEnter(CountryId country, int province) => world.GetOwner(province) == country;

    private void Halt(Division division, GameTime now)
    {
        division.Path.Clear();
        division.StageHoursLeft = 0;
        events.Add(new DivisionHalted(now, division.Id, world.Provinces[division.Location].Id));
    }
}

using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>Checks that a scenario is complete and free of contradictions.</summary>
public static class WorldDataValidator
{
    /// <summary>Returns normally only if the data can be used.</summary>
    /// <exception cref="WorldDataException">Lists every problem found.</exception>
    public static void Validate(WorldData world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var problems = new List<string>();
        var countries = Unique(world.Countries.Select(country => country.Id), "country", problems);
        var provinces = Unique(world.Provinces.Select(province => province.Id), "province", problems);
        var shapes = Unique(world.Geometries.Select(geometry => geometry.Province), "geometry", problems);

        problems.AddRange(provinces.Except(shapes).Select(id => $"{id} has no geometry."));
        problems.AddRange(shapes.Except(provinces).Select(id => $"Geometry for unknown province {id}."));
        problems.AddRange(world.Ownerships.Where(entry => !provinces.Contains(entry.Province))
            .Select(entry => $"Ownership of unknown province {entry.Province}."));
        problems.AddRange(world.Ownerships.Where(entry => !countries.Contains(entry.Country))
            .Select(entry => $"{entry.Province} belongs to unknown country {entry.Country}."));
        problems.AddRange(world.Ownerships.GroupBy(entry => (entry.Province, entry.ValidFrom))
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key.Province} has several owners at {group.Key.ValidFrom}."));

        var ownedAtStart = world.Ownerships.Where(entry => entry.ValidFrom <= world.StartTime)
            .Select(entry => entry.Province).ToHashSet();
        problems.AddRange(provinces.Except(ownedAtStart).Select(id => $"{id} has no owner at the start."));
        foreach (var geometry in world.Geometries)
        {
            if (geometry.Polygons.Count == 0
                || geometry.Polygons.Any(polygon => polygon.Holes.Append(polygon.Shell).Any(ring => ring.Count < 3)))
            {
                problems.Add($"{geometry.Province} has an empty or degenerate shape.");
            }
        }

        CheckDivisions(world, problems);
        if (problems.Count > 0)
        {
            throw new WorldDataException($"Scenario '{world.ScenarioId}' is invalid:\n{string.Join('\n', problems)}");
        }
    }

    private static void CheckDivisions(WorldData world, List<string> problems)
    {
        var types = Unique(world.UnitTypes.Select(type => type.Id), "unit type", problems);
        problems.AddRange(world.UnitTypes.Where(type => type.KilometresPerDay <= 0)
            .Select(type => $"{type.Id} has no speed."));
        Unique(world.Divisions.Select(division => division.Id), "division", problems);
        var owners = world.Ownerships.Where(entry => entry.ValidFrom <= world.StartTime)
            .GroupBy(entry => entry.Province)
            .ToDictionary(group => group.Key, group => group.MaxBy(entry => entry.ValidFrom)!.Country);
        foreach (var division in world.Divisions)
        {
            if (division.Id.Value <= 0)
            {
                problems.Add($"Division number {division.Id} is not positive.");
            }

            if (!types.Contains(division.Type))
            {
                problems.Add($"Division {division.Id} has unknown type {division.Type}.");
            }

            if (!owners.TryGetValue(division.Location, out var owner) || owner != division.Owner)
            {
                problems.Add($"Division {division.Id} stands in {division.Location}, which does not belong to {division.Owner}.");
            }
        }
    }

    private static HashSet<T> Unique<T>(IEnumerable<T> ids, string kind, List<string> problems)
    {
        var seen = new HashSet<T>();
        foreach (var id in ids)
        {
            if (!seen.Add(id))
            {
                problems.Add($"Duplicate {kind} {id}.");
            }
        }

        return seen;
    }
}

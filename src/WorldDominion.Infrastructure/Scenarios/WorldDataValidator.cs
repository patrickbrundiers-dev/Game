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

        problems.AddRange(world.Provinces.Where(province => province.Industry < 0 || province.Population < 0)
            .Select(province => $"{province.Id} has negative industry or population."));
        var owners = world.Ownerships.Where(entry => entry.ValidFrom <= world.StartTime)
            .GroupBy(entry => entry.Province)
            .ToDictionary(group => group.Key, group => group.MaxBy(entry => entry.ValidFrom)!.Country);
        foreach (var country in world.Countries)
        {
            if (!owners.TryGetValue(country.CapitalProvince, out var owner) || owner != country.Id)
            {
                problems.Add($"The capital province {country.CapitalProvince} does not belong to {country.Id}.");
            }

            if (country.Ai.Aggression is < 0 or > 100)
            {
                problems.Add($"The aggression of {country.Id} is not between 0 and 100.");
            }
        }

        problems.AddRange(world.Countries.Where(country => country.Navy < 0 || country.Economy == EconomyMode.War)
            .Select(country => $"{country.Id} has a negative navy or begins with a war economy."));
        CheckGoods(world, problems);
        CheckDivisions(world, owners, problems);
        CheckTreaties(world, countries, problems);
        problems.AddRange(world.Goals
            .Where(goal => !countries.Contains(goal.Country) || !countries.Contains(goal.Target) || goal.Country == goal.Target)
            .Select(goal => $"{goal} needs two different known countries."));
        if (problems.Count > 0)
        {
            throw new WorldDataException($"Scenario '{world.ScenarioId}' is invalid:\n{string.Join('\n', problems)}");
        }
    }

    private static void CheckGoods(WorldData world, List<string> problems)
    {
        var goods = Unique(world.Goods.Select(good => good.Id), "good", problems);
        var known = new HashSet<GoodId>();
        foreach (var good in world.Goods)
        {
            Check($"The recipe of {good.Id}", good.Inputs, known);
            known.Add(good.Id);
            if (good.Price < 0 || good.Work < 0 || (good.IsRaw && good.Work > 0) || (!good.IsRaw && good.Work == 0))
            {
                problems.Add($"{good.Id} needs a price of at least 0, and work only if it is made in factories.");
            }
        }

        var raw = world.Goods.Where(good => good.IsRaw).Select(good => good.Id).ToHashSet();
        foreach (var province in world.Provinces)
        {
            Check($"The ground of {province.Id}", province.Deposits, raw);
        }

        foreach (var type in world.UnitTypes)
        {
            Check($"The equipment of {type.Id}", type.Equipment, goods);
            Check($"The daily need of {type.Id}", type.DailyNeeds, goods);
        }

        Check("A factory", world.Factory.Materials, goods);
        if (world.Factory.Cost <= 0)
        {
            problems.Add("A factory needs a positive cost.");
        }

        void Check(string what, IReadOnlyList<GoodAmount> amounts, HashSet<GoodId> allowed)
        {
            problems.AddRange(amounts.Where(entry => !allowed.Contains(entry.Good) || entry.Amount <= 0)
                .Select(entry => $"{what} cannot contain {entry.Amount} of {entry.Good}."));
            Unique(amounts.Select(entry => entry.Good), $"good in {what}:", problems);
        }
    }

    private static void CheckDivisions(
        WorldData world, Dictionary<ProvinceId, CountryId> owners, List<string> problems)
    {
        var types = Unique(world.UnitTypes.Select(type => type.Id), "unit type", problems);
        problems.AddRange(world.UnitTypes
            .Where(type => type.KilometresPerDay <= 0 || type.Attack <= 0 || type.Defense <= 0 || type.Cost <= 0 || type.Soldiers < 0)
            .Select(type => $"{type.Id} needs a positive speed, attack, defense and cost, and no negative soldiers."));
        Unique(world.Divisions.Select(division => division.Id), "division", problems);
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

    private static void CheckTreaties(WorldData world, HashSet<CountryId> countries, List<string> problems)
    {
        for (var i = 0; i < world.Treaties.Count; i++)
        {
            var treaty = world.Treaties[i];
            if (!countries.Contains(treaty.First) || !countries.Contains(treaty.Second) || treaty.First == treaty.Second)
            {
                problems.Add($"{treaty} needs two different known countries.");
            }

            if (treaty.Until <= treaty.From)
            {
                problems.Add($"{treaty} ends before it begins.");
            }

            var isMutual = treaty.Kind != TreatyKind.Guarantee;
            if (world.Treaties.Take(i).Any(other => other.Kind == treaty.Kind
                && ((other.First, other.Second) == (treaty.First, treaty.Second)
                    || (isMutual && (other.Second, other.First) == (treaty.First, treaty.Second)))))
            {
                problems.Add($"{treaty} exists twice.");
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

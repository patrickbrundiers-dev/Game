using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Scenarios;

/// <summary>Checks that a scenario is complete and free of contradictions.</summary>
public static class WorldDataValidator
{
    /// <summary>New or missing inhabitants for 100,000 per year.</summary>
    private const int MostGrowth = 10_000;

    /// <summary>The simulation keeps sets of sea zones and straits as the bits of a number.</summary>
    private const int MaxSeaZones = 64;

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

        problems.AddRange(world.Countries.Where(country => country.Economy == EconomyMode.War)
            .Select(country => $"{country.Id} begins with a war economy."));
        CheckPopulation(world, problems);
        CheckLand(world, provinces, problems);
        CheckSeas(world, provinces, problems);
        CheckGoods(world, problems);
        CheckDivisions(world, owners, problems);
        CheckTreaties(world, countries, problems);
        CheckTechnologies(world, countries, problems);
        problems.AddRange(world.Goals
            .Where(goal => !countries.Contains(goal.Country) || !countries.Contains(goal.Target) || goal.Country == goal.Target)
            .Select(goal => $"{goal} needs two different known countries."));
        if (world.Order is { } order && (order.GreatPowers < 0 || order.From < world.StartTime))
        {
            problems.Add($"{order} needs a number of great powers and may not begin before the scenario.");
        }

        if (problems.Count > 0)
        {
            throw new WorldDataException($"Scenario '{world.ScenarioId}' is invalid:\n{string.Join('\n', problems)}");
        }
    }

    private static void CheckLand(WorldData world, HashSet<ProvinceId> provinces, List<string> problems)
    {
        var terrains = Unique((world.Land?.Terrains ?? []).Select(terrain => terrain.Id), "terrain", problems);
        problems.AddRange(world.Provinces.Where(province => province.Terrain is { } terrain && !terrains.Contains(terrain))
            .Select(province => $"{province.Id} has unknown terrain {province.Terrain}."));
        problems.AddRange(world.Provinces.Where(province => province.Climate.Length is not (0 or 12) || province.Climate.Any(month => !"DMS".Contains(month)))
            .Select(province => $"The climate of {province.Id} needs D, M or S for every month."));
        problems.AddRange(world.Provinces
            .Where(province => province.Fortification < 0 || province.Fortification > (world.Land?.Fortification.MostLevels ?? 0))
            .Select(province => $"The fortifications of {province.Id} have an impossible level."));
        if (world.Land is not { } land)
        {
            return;
        }

        problems.AddRange(land.Terrains
            .Where(terrain => terrain.AttackPenalty is < 0 or > 100 || terrain.VehiclePenalty is < 0 or > 100 || terrain.MarchPercent < 100)
            .Select(terrain => $"{terrain.Id} needs penalties between 0 and 100 and may not make marches faster."));
        problems.AddRange(land.Weathers
            .Where(weather => weather.AttackPenalty is < 0 or > 100 || weather.MarchPercent < 100 || weather.RecoveryPercent is < 0 or > 100)
            .Select(weather => $"The weather {weather.Ground} needs shares between 0 and 100 and may not make marches faster."));
        problems.AddRange(land.Weathers.GroupBy(weather => weather.Ground).Where(group => group.Count() > 1)
            .Select(group => $"The weather {group.Key} is there several times."));
        problems.AddRange(land.Rivers
            .Where(river => !provinces.Contains(river.First) || !provinces.Contains(river.Second) || river.First.CompareTo(river.Second) >= 0)
            .Select(river => $"{river} needs two known provinces in order."));
        problems.AddRange(land.Rivers.GroupBy(river => river).Where(group => group.Count() > 1)
            .Select(group => $"{group.Key} is there several times."));
        if (land.RiverPenalty is < 0 or > 100 || land.Fortification is { MostLevels: < 0 } or { PenaltyPerLevel: < 0 or > 100 } or { Cost: <= 0 })
        {
            problems.Add("Rivers and fortifications need penalties between 0 and 100, and fortifications need a price.");
        }
    }

    private static void CheckPopulation(WorldData world, List<string> problems)
    {
        var regions = Unique(world.PopulationRegions.Select(region => region.Id), "population region", problems);
        problems.AddRange(world.Provinces.Where(province => province.Region is { } region && !regions.Contains(region))
            .Select(province => $"{province.Id} is in unknown population region {province.Region}."));
        foreach (var region in world.PopulationRegions)
        {
            if (region.Growth.Count == 0
                || region.Growth.Any(growth => growth.Rate is < -MostGrowth or > MostGrowth)
                || region.Growth.Zip(region.Growth.Skip(1)).Any(pair => pair.First.Year >= pair.Second.Year))
            {
                problems.Add($"{region.Id} needs a growth of at most {MostGrowth} per 100,000 for years in ascending order.");
            }
        }
    }

    private static void CheckSeas(WorldData world, HashSet<ProvinceId> provinces, List<string> problems)
    {
        var zones = Unique(world.Seas.Select(zone => zone.Id), "sea zone", problems);
        if (zones.Count > MaxSeaZones || world.Straits.Count > MaxSeaZones)
        {
            problems.Add($"There are {zones.Count} sea zones and {world.Straits.Count} straits, but only {MaxSeaZones} are possible.");
        }

        var links = world.Seas.SelectMany(zone => zone.Links.Select(link => (From: zone.Id, To: link))).ToHashSet();
        problems.AddRange(links.Where(link => link.From == link.To || !links.Contains((link.To, link.From)))
            .Select(link => $"The link from {link.From} to {link.To} does not lead to another zone and back."));
        foreach (var strait in world.Straits)
        {
            if (!links.Contains((strait.First, strait.Second)) || strait.Guards.Count == 0 || !strait.Guards.All(provinces.Contains))
            {
                problems.Add($"The strait between {strait.First} and {strait.Second} needs a link and known provinces.");
            }
        }

        foreach (var zone in world.Seas)
        {
            problems.AddRange(zone.Coasts.Where(coast => !provinces.Contains(coast)).Select(coast => $"{zone.Id} has unknown coast {coast}."));
            if (zone.Shapes.Count == 0 || zone.Shapes.Any(shape => shape.Shell.Count < 3))
            {
                problems.Add($"{zone.Id} has an empty or degenerate shape.");
            }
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
        if (world.Land?.Fortification is { } fortification)
        {
            Check("A fortification", fortification.Materials, goods);
        }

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
            else if (world.UnitTypes.First(type => type.Id == division.Type).IsNaval != division.Location.IsSea)
            {
                problems.Add($"Division {division.Id} of type {division.Type} cannot be in {division.Location}.");
            }

            // Warships belong into a sea zone with a province of their own.
            ProvinceId[] places = division.Location.Province is { } province
                ? [province]
                : [.. world.Seas.Where(zone => zone.Id == division.Location.Zone).SelectMany(zone => zone.Coasts)];
            if (!places.Any(place => owners.TryGetValue(place, out var owner) && owner == division.Owner))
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
                && !(other.Until <= treaty.From) && !(treaty.Until <= other.From)
                && ((other.First, other.Second) == (treaty.First, treaty.Second)
                    || (isMutual && (other.Second, other.First) == (treaty.First, treaty.Second)))))
            {
                problems.Add($"{treaty} exists twice at the same time.");
            }
        }
    }

    private static void CheckTechnologies(WorldData world, HashSet<CountryId> countries, List<string> problems)
    {
        Unique(world.Technologies.Select(technology => technology.Id), "technology", problems);
        var (known, year) = (new HashSet<TechnologyId>(), int.MinValue);
        var national = new Dictionary<TechnologyId, HashSet<CountryId>>();
        foreach (var technology in world.Technologies)
        {
            if (technology.Year < year || technology.Year is < 1 or > 9999)
            {
                problems.Add($"{technology.Id} is not in the order of the years.");
            }

            if (technology.Cost <= 0)
            {
                problems.Add($"{technology.Id} needs a positive cost.");
            }

            problems.AddRange(technology.Requires.Where(required => !known.Contains(required))
                .Select(required => $"{technology.Id} requires {required}, which does not come before it."));
            problems.AddRange(technology.Effects
                .Where(effect => effect.Percent <= 0 || (effect.Units is not null && effect.Kind > ResearchEffectKind.Speed))
                .Select(effect => $"{technology.Id} cannot have the effect {effect}."));

            // Whoever can research a technology must be able to research everything that leads to it.
            var origins = Unique(technology.Origins.Select(origin => origin.Country), $"origin of {technology.Id}:", problems);
            problems.AddRange(technology.Origins
                .Where(origin => !countries.Contains(origin.Country) || origin.Year < 1 || origin.Year > technology.Year)
                .Select(origin => $"{technology.Id} cannot come from {origin.Country} in {origin.Year}."));
            problems.AddRange(technology.Requires
                .Where(required => national.TryGetValue(required, out var owners) && !(technology.IsNational && origins.IsSubsetOf(owners)))
                .Select(required => $"{technology.Id} requires {required}, which is closed to some countries."));
            if (technology.IsNational)
            {
                national[technology.Id] = origins;
                if (origins.Count == 0)
                {
                    problems.Add($"{technology.Id} is national but comes from no country.");
                }
            }

            known.Add(technology.Id);
            year = technology.Year;
        }

        var types = world.UnitTypes.DistinctBy(type => type.Id).ToDictionary(type => type.Id);
        foreach (var type in world.UnitTypes)
        {
            if (type.Requires is { } required && !known.Contains(required))
            {
                problems.Add($"{type.Id} requires unknown technology {required}.");
            }

            if (type.IsAir ? type.Range <= 0 : type.Range != 0)
            {
                problems.Add($"{type.Id} needs a range if it flies, and none otherwise.");
            }

            if (type.Protection <= 0)
            {
                problems.Add($"{type.Id} needs a positive protection.");
            }

            // Following the successors has to come to an end.
            var seen = new HashSet<UnitTypeId> { type.Id };
            for (var next = type.Successor; next is { } id; next = types[id].Successor)
            {
                if (!types.TryGetValue(id, out var successor) || successor.IsNaval != type.IsNaval || successor.IsAir != type.IsAir || !seen.Add(id))
                {
                    problems.Add($"{type.Id} cannot be replaced by {id}.");
                    break;
                }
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

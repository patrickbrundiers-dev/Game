using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Brings a saved game up to a later version of its scenario in which a province has been split into several ones.
/// Whatever was true for the old province is then true for its parts, and factories, inhabitants and troops are shared out.
/// </summary>
internal sealed class SplitProvinces
{
    private readonly WorldData _scenario;
    private readonly Dictionary<ProvinceId, ProvinceDefinition[]> _parts;

    private SplitProvinces(WorldData scenario, Dictionary<ProvinceId, ProvinceDefinition[]> parts) => (_scenario, _parts) = (scenario, parts);

    /// <summary>Returns the same game if no province of it has been split since.</summary>
    public static GameSnapshot Upgrade(WorldData scenario, GameSnapshot snapshot)
    {
        var saved = snapshot.Owners.Select(entry => entry.Province).ToHashSet();
        var parts = scenario.Provinces.Where(province => province.Formerly is { } old && saved.Contains(old))
            .GroupBy(province => province.Formerly!.Value)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(part => part.Industry).ThenBy(part => part.Id).ToArray());
        return parts.Count == 0 ? snapshot : new SplitProvinces(scenario, parts).Upgrade(snapshot);
    }

    private GameSnapshot Upgrade(GameSnapshot snapshot)
    {
        var count = 0;
        return snapshot with
        {
            Owners = Spread(snapshot.Owners, entry => entry.Province, (entry, part) => entry with { Province = part }),
            Factories = Sorted(
                snapshot.Factories.SelectMany(entry => Share(entry.Province, entry.Count, part => part.Industry).Select(share => new ProvinceFactories(share.Part, (int)share.Amount))),
                entry => entry.Province),
            Populations = Sorted(
                snapshot.Populations.SelectMany(entry => Share(entry.Province, entry.Count, part => part.Population).Select(share => new ProvincePopulation(share.Part, share.Amount))),
                entry => entry.Province),
            Damage = Spread(snapshot.Damage, entry => entry.Province, (entry, part) => entry with { Province = part }),
            Fortifications = Spread(snapshot.Fortifications, entry => entry.Province, (entry, part) => entry with { Province = part }),
            Conferences = [.. snapshot.Conferences.Select(conference => conference with { Provinces = [.. conference.Provinces.SelectMany(PartsOf).Order()] })],
            Economies = [.. snapshot.Economies.Select(economy => economy with
            {
                Construction = [.. economy.Construction.Select(item => item with { Province = MainPart(item.Province) })],
            })],
            Divisions = [.. snapshot.Divisions.Select(division => Move(division, ref count))],
            Events = snapshot.Events is not { } events ? null : events with
            {
                Open = [.. events.Open.Select(open => open.Province is { } place ? open with { Province = MainPart(place) } : open)],
                News = [.. events.News.Select(item => item.Province is { } place ? item with { Province = MainPart(place) } : item)],
            },
            Nuclear = snapshot.Nuclear is not { } nuclear ? null : nuclear with
            {
                Fallout = Spread(nuclear.Fallout, entry => entry.Province, (entry, part) => entry with { Province = part }),
            },
            Wishes = snapshot.Wishes?.Select(wish => wish.Province is { } place ? wish with { Province = MainPart(place) } : wish).ToArray(),
        };
    }

    private static T[] Sorted<T>(IEnumerable<T> entries, Func<T, ProvinceId> province) => [.. entries.OrderBy(province)];

    private T[] Spread<T>(IEnumerable<T> entries, Func<T, ProvinceId> province, Func<T, ProvinceId, T> change) =>
        Sorted(entries.SelectMany(entry => PartsOf(province(entry)).Select(part => change(entry, part))), province);

    private IEnumerable<ProvinceId> PartsOf(ProvinceId id) => _parts.TryGetValue(id, out var parts) ? parts.Select(part => part.Id) : [id];

    private ProvinceId MainPart(ProvinceId id) => _parts.TryGetValue(id, out var parts) ? parts[0].Id : id;

    /// <summary>Divides an amount in the proportions of the scenario. Whatever is left after rounding goes to the main part.</summary>
    private IEnumerable<(ProvinceId Part, long Amount)> Share(ProvinceId id, long amount, Func<ProvinceDefinition, int> weight)
    {
        if (!_parts.TryGetValue(id, out var parts))
        {
            return [(id, amount)];
        }

        var total = Math.Max(1, parts.Sum(part => (long)weight(part)));
        long[] shares = [.. parts.Select(part => (long)((Int128)amount * weight(part) / total))];
        shares[0] += amount - shares.Sum();
        return parts.Select((part, i) => (part.Id, shares[i]));
    }

    /// <summary>Troops in an old province stand in its parts from now on. Ways end where an old province began, those across the sea at its coast.</summary>
    private DivisionSnapshot Move(DivisionSnapshot division, ref int count)
    {
        if (division.Location.Province is { } place && _parts.TryGetValue(place, out var parts))
        {
            return Stop(division) with { Location = new(parts[count++ % parts.Length].Id) };
        }

        var steps = division.Path.TakeWhile(step => step.Province is not { } to || !_parts.ContainsKey(to)).ToList();
        if (steps.Count == division.Path.Count)
        {
            return division;
        }

        var last = steps.Count > 0 ? steps[^1] : division.Location;
        if (last.Zone is { } zone)
        {
            var coasts = _scenario.Seas.Single(sea => sea.Id == zone).Coasts;
            var target = _parts[division.Path[steps.Count].Province!.Value].Where(part => coasts.Contains(part.Id)).Select(part => (ProvinceId?)part.Id).FirstOrDefault();
            steps.Add(new(target ?? coasts[0]));
        }

        return steps.Count == 0 ? Stop(division) : division with { Path = steps };
    }

    private static DivisionSnapshot Stop(DivisionSnapshot division) => division with { Path = [], StageHoursLeft = 0, IsRetreating = false };
}

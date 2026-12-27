using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Which provinces touch each other, at which sea zones they lie and how far apart everything is. Provinces are numbered in
/// the order of their IDs. A place is a province or a sea zone; the zones follow after the last province.
/// Only basic arithmetic is used, because the results of library functions such as cosine can differ between computers.
/// </summary>
public sealed class ProvinceGraph
{
    private const double KilometresPerDegree = 111.195;

    /// <summary>Ships are this many times faster than infantry.</summary>
    private const int SeaAdvantage = 16;

    /// <summary>Going aboard or ashore costs as much as this many kilometres on foot.</summary>
    private const int HarbourCost = 30;

    private readonly Link[][] _links;
    private readonly int[][] _seas;
    private readonly int[][] _coasts;
    private readonly ulong[] _seaLinks;
    private readonly (double Longitude, double Latitude)[] _centres;

    /// <summary>Builds the graph. Neighbours share at least one edge, which the map build guarantees.</summary>
    /// <param name="geometries">One shape per province, sorted by ID.</param>
    /// <param name="seas">All sea zones, at most 64.</param>
    /// <param name="getEffort">Tells how long a march from one province to a neighbour at some distance seems. Without it only the distance counts.</param>
    public ProvinceGraph(IReadOnlyList<ProvinceGeometry> geometries, IReadOnlyList<SeaZoneDefinition>? seas = null, Func<int, int, int, int>? getEffort = null)
    {
        ArgumentNullException.ThrowIfNull(geometries);
        seas ??= [];
        var neighbours = new SortedSet<int>[geometries.Count];
        var firstOwner = new Dictionary<(GeoPoint, GeoPoint), int>();
        for (var i = 0; i < geometries.Count; i++)
        {
            neighbours[i] = [];
            foreach (var polygon in geometries[i].Polygons)
            {
                AddEdges(polygon.Shell, i);
                foreach (var hole in polygon.Holes)
                {
                    AddEdges(hole, i);
                }
            }
        }

        _centres =
        [
            .. geometries.Select(geometry => Centre(geometry.Polygons[0].Shell)),
            .. seas.Select(zone => (
                zone.Centre.Longitude / (double)GeoPoint.UnitsPerDegree, zone.Centre.Latitude / (double)GeoPoint.UnitsPerDegree)),
        ];
        _links = [.. neighbours.Select((set, i) => set.Select(j => ToLink(i, j)).ToArray())];

        var provinceIndex = geometries.Select((geometry, i) => (geometry.Province, i)).ToDictionary(entry => entry.Province, entry => entry.i);
        var zoneIndex = seas.Select((zone, i) => (zone.Id, i)).ToDictionary(entry => entry.Id, entry => entry.i);
        _coasts = [.. seas.Select(zone => zone.Coasts.Select(coast => provinceIndex[coast]).Order().ToArray())];
        _seas = [.. geometries.Select((_, province) => Enumerable.Range(0, seas.Count).Where(zone => _coasts[zone].Contains(province)).ToArray())];
        _seaLinks = [.. seas.Select(zone => zone.Links.Aggregate(0UL, (links, link) => links | (1UL << zoneIndex[link])))];

        Link ToLink(int from, int to)
        {
            var kilometres = Distance(_centres[from], _centres[to]);
            return new Link(to, kilometres, getEffort?.Invoke(from, to, kilometres) ?? kilometres);
        }

        void AddEdges(IReadOnlyList<GeoPoint> ring, int province)
        {
            var from = ring[^1];
            foreach (var to in ring)
            {
                var key = (from.Longitude, from.Latitude).CompareTo((to.Longitude, to.Latitude)) < 0 ? (from, to) : (to, from);
                if (!firstOwner.TryAdd(key, province) && firstOwner[key] != province)
                {
                    neighbours[province].Add(firstOwner[key]);
                    neighbours[firstOwner[key]].Add(province);
                }

                from = to;
            }
        }
    }

    /// <summary>A neighbouring province.</summary>
    /// <param name="Province">Its number.</param>
    /// <param name="Kilometres">Distance between the centres, at least 1.</param>
    /// <param name="Effort">The same for a march, where difficult land counts more.</param>
    public readonly record struct Link(int Province, int Kilometres, int Effort);

    /// <summary>The neighbours of a province, sorted by number.</summary>
    public IReadOnlyList<Link> GetNeighbours(int province) => _links[province];

    /// <summary>Number of provinces.</summary>
    public int Provinces => _links.Length;

    /// <summary>Number of sea zones.</summary>
    public int SeaZones => _coasts.Length;

    /// <summary>Whether a place is a sea zone.</summary>
    public bool IsSea(int place) => place >= _links.Length;

    /// <summary>The place of a sea zone.</summary>
    public int ToPlace(int zone) => _links.Length + zone;

    /// <summary>The number of the sea zone at a place.</summary>
    public int ToZone(int place) => place - _links.Length;

    /// <summary>The sea zones at which a province lies.</summary>
    public IReadOnlyList<int> GetSeas(int province) => _seas[province];

    /// <summary>The provinces at a sea zone.</summary>
    public IReadOnlyList<int> GetCoasts(int zone) => _coasts[zone];

    /// <summary>The zones that ships can reach from a zone, as the bits of a number.</summary>
    public ulong GetSeaLinks(int zone) => _seaLinks[zone];

    /// <summary>Whether a province lies at the sea.</summary>
    public bool IsCoastal(int province) => _seas[province].Length > 0;

    /// <summary>Whether divisions can go from one place to another in one stage.</summary>
    public bool AreLinked(int from, int to) => (IsSea(from), IsSea(to)) switch
    {
        (false, false) => _links[from].Any(link => link.Province == to),
        (true, true) => (_seaLinks[ToZone(from)] & (1UL << ToZone(to))) != 0,
        (true, false) => _coasts[ToZone(from)].Contains(to),
        (false, true) => _coasts[ToZone(to)].Contains(from),
    };

    /// <summary>
    /// Distances from several starting points through provinces that may be entered.
    /// <see cref="int.MaxValue"/> marks provinces that cannot be reached.
    /// </summary>
    /// <param name="starts">Provinces with their distance at the start.</param>
    /// <param name="canEnter">Which provinces may be passed. It is not asked about the starting points.</param>
    public int[] GetDistances(IEnumerable<(int Province, int Distance)> starts, Func<int, bool> canEnter)
    {
        ArgumentNullException.ThrowIfNull(starts);
        ArgumentNullException.ThrowIfNull(canEnter);
        var distances = new int[_links.Length];
        Array.Fill(distances, int.MaxValue);
        var open = new PriorityQueue<int, (int Distance, int Province)>();
        foreach (var (province, distance) in starts)
        {
            if (distance < distances[province])
            {
                distances[province] = distance;
                open.Enqueue(province, (distance, province));
            }
        }

        while (open.TryDequeue(out var current, out var priority))
        {
            if (priority.Distance > distances[current])
            {
                continue;
            }

            foreach (var link in _links[current])
            {
                var distance = priority.Distance + link.Kilometres;
                if (distance < distances[link.Province] && canEnter(link.Province))
                {
                    distances[link.Province] = distance;
                    open.Enqueue(link.Province, (distance, link.Province));
                }
            }
        }

        return distances;
    }

    /// <summary>Distance between the centres of two neighbours.</summary>
    /// <exception cref="ArgumentException">The provinces do not touch.</exception>
    public int GetDistance(int from, int to)
    {
        var index = Array.FindIndex(_links[from], link => link.Province == to);
        return index >= 0
            ? _links[from][index].Kilometres
            : throw new ArgumentException($"Provinces {from} and {to} do not touch.", nameof(to));
    }

    /// <summary>What a march between two neighbours is like, in kilometres on open land.</summary>
    /// <exception cref="ArgumentException">The provinces do not touch.</exception>
    public int GetEffort(int from, int to)
    {
        var index = Array.FindIndex(_links[from], link => link.Province == to);
        return index >= 0
            ? _links[from][index].Effort
            : throw new ArgumentException($"Provinces {from} and {to} do not touch.", nameof(to));
    }

    /// <summary>Distance between the centres of any two places as the crow flies. Good up to some thousand kilometres.</summary>
    public int GetDirectDistance(int from, int to) => Distance(_centres[from], _centres[to]);

    /// <summary>Finds the fastest way through provinces that may be entered. Equal ways are decided by province number.</summary>
    /// <returns>The provinces after the start, the target last, or null if there is no way.</returns>
    public IReadOnlyList<int>? FindPath(int start, int target, Func<int, bool> canEnter)
    {
        ArgumentNullException.ThrowIfNull(canEnter);
        var distances = new int[_links.Length];
        var previous = new int[_links.Length];
        Array.Fill(distances, int.MaxValue);
        distances[start] = 0;
        var open = new PriorityQueue<int, (int Distance, int Province)>();
        open.Enqueue(start, (0, start));
        while (open.TryDequeue(out var current, out var priority))
        {
            if (current == target)
            {
                var path = new List<int>();
                for (var step = target; step != start; step = previous[step])
                {
                    path.Add(step);
                }

                path.Reverse();
                return path;
            }

            if (priority.Distance > distances[current])
            {
                continue;
            }

            foreach (var link in _links[current])
            {
                var distance = distances[current] + link.Effort;
                if (distance < distances[link.Province] && canEnter(link.Province))
                {
                    distances[link.Province] = distance;
                    previous[link.Province] = current;
                    open.Enqueue(link.Province, (distance, link.Province));
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the best way over land and sea. A kilometre at sea counts far less than one on foot, but going aboard and
    /// ashore takes time. Equal ways are decided by number.
    /// </summary>
    /// <param name="start">A province or sea zone.</param>
    /// <param name="isTarget">Which places are a target. The nearest one is chosen.</param>
    /// <param name="canEnter">Which places may be passed.</param>
    /// <param name="getLinks">The zones that can be reached from a zone, as the bits of a number.</param>
    /// <param name="onlySea">Whether the way must not touch land, as for warships.</param>
    /// <returns>The places after the start, the target last, or null if there is no way.</returns>
    public IReadOnlyList<int>? FindSeaPath(int start, Func<int, bool> isTarget, Func<int, bool> canEnter, Func<int, ulong> getLinks, bool onlySea = false)
    {
        ArgumentNullException.ThrowIfNull(isTarget);
        ArgumentNullException.ThrowIfNull(canEnter);
        ArgumentNullException.ThrowIfNull(getLinks);
        var costs = new int[_centres.Length];
        var previous = new int[_centres.Length];
        Array.Fill(costs, int.MaxValue);
        costs[start] = 0;
        var open = new PriorityQueue<int, (int Cost, int Place)>();
        open.Enqueue(start, (0, start));
        while (open.TryDequeue(out var current, out var priority))
        {
            if (priority.Cost > costs[current])
            {
                continue;
            }

            if (current != start && isTarget(current))
            {
                var path = new List<int>();
                for (var step = current; step != start; step = previous[step])
                {
                    path.Add(step);
                }

                path.Reverse();
                return path;
            }

            if (IsSea(current))
            {
                var zone = ToZone(current);
                var links = getLinks(zone);
                for (var next = 0; next < _seaLinks.Length; next++)
                {
                    if ((links & (1UL << next)) != 0)
                    {
                        Try(current, ToPlace(next), Math.Max(1, GetDirectDistance(current, ToPlace(next)) / SeaAdvantage));
                    }
                }

                foreach (var coast in onlySea ? [] : _coasts[zone])
                {
                    Try(current, coast, HarbourCost + (GetDirectDistance(current, coast) / SeaAdvantage));
                }
            }
            else
            {
                foreach (var link in _links[current])
                {
                    Try(current, link.Province, link.Effort);
                }

                foreach (var zone in _seas[current])
                {
                    Try(current, ToPlace(zone), HarbourCost + (GetDirectDistance(current, ToPlace(zone)) / SeaAdvantage));
                }
            }
        }

        return null;

        void Try(int from, int to, int cost)
        {
            var total = costs[from] + cost;
            if (total < costs[to] && canEnter(to))
            {
                costs[to] = total;
                previous[to] = from;
                open.Enqueue(to, (total, to));
            }
        }
    }

    private static (double Longitude, double Latitude) Centre(IReadOnlyList<GeoPoint> ring)
    {
        // Measured from the first point, which keeps the numbers small and the result exact enough.
        var origin = ring[0];
        double area = 0, x = 0, y = 0;
        for (var i = 1; i < ring.Count - 1; i++)
        {
            var (ax, ay) = ((double)ring[i].Longitude - origin.Longitude, (double)ring[i].Latitude - origin.Latitude);
            var (bx, by) = ((double)ring[i + 1].Longitude - origin.Longitude, (double)ring[i + 1].Latitude - origin.Latitude);
            var part = (ax * by) - (bx * ay);
            area += part;
            x += part * (ax + bx);
            y += part * (ay + by);
        }

        return area == 0
            ? (origin.Longitude / (double)GeoPoint.UnitsPerDegree, origin.Latitude / (double)GeoPoint.UnitsPerDegree)
            : ((origin.Longitude + (x / (3 * area))) / GeoPoint.UnitsPerDegree,
                (origin.Latitude + (y / (3 * area))) / GeoPoint.UnitsPerDegree);
    }

    /// <summary>Good for neighbours, too coarse for far away points.</summary>
    private static int Distance((double Longitude, double Latitude) a, (double Longitude, double Latitude) b)
    {
        var east = Math.Abs(a.Longitude - b.Longitude);
        east = Math.Min(east, 360 - east) * Cosine((a.Latitude + b.Latitude) / 2);
        var north = a.Latitude - b.Latitude;
        return Math.Max(1, (int)((Math.Sqrt((east * east) + (north * north)) * KilometresPerDegree) + 0.5));
    }

    /// <summary>Cosine as a power series. The error stays below 0.0001 up to 90 degrees.</summary>
    private static double Cosine(double degrees)
    {
        var x = degrees * 3.14159265358979 / 180;
        var square = x * x;
        return 1 - (square / 2 * (1 - (square / 12 * (1 - (square / 30 * (1 - (square / 56)))))));
    }
}

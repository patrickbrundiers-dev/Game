using WorldDominion.Contracts;

namespace WorldDominion.Simulation;

/// <summary>
/// Which provinces touch each other and how far apart they are. Provinces are numbered in the order of their IDs.
/// Only basic arithmetic is used, because the results of library functions such as cosine can differ between computers.
/// </summary>
public sealed class ProvinceGraph
{
    private const double KilometresPerDegree = 111.195;

    private readonly Link[][] _links;
    private readonly bool[] _coastal;
    private readonly (double Longitude, double Latitude)[] _centres;

    /// <summary>Builds the graph. Neighbours share at least one edge, which the map build guarantees.</summary>
    /// <param name="geometries">One shape per province, sorted by ID.</param>
    public ProvinceGraph(IReadOnlyList<ProvinceGeometry> geometries)
    {
        ArgumentNullException.ThrowIfNull(geometries);
        var neighbours = new SortedSet<int>[geometries.Count];
        var firstOwner = new Dictionary<(GeoPoint, GeoPoint), int>();
        var shared = new HashSet<(GeoPoint, GeoPoint)>();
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

        // An edge that only one province has lies at the sea.
        _coastal = new bool[geometries.Count];
        foreach (var (edge, province) in firstOwner)
        {
            _coastal[province] |= !shared.Contains(edge);
        }

        _centres = [.. geometries.Select(geometry => Centre(geometry.Polygons[0].Shell))];
        _links = [.. neighbours.Select((set, i) => set.Select(j => new Link(j, Distance(_centres[i], _centres[j]))).ToArray())];

        void AddEdges(IReadOnlyList<GeoPoint> ring, int province)
        {
            var from = ring[^1];
            foreach (var to in ring)
            {
                var key = (from.Longitude, from.Latitude).CompareTo((to.Longitude, to.Latitude)) < 0 ? (from, to) : (to, from);
                if (!firstOwner.TryAdd(key, province) && firstOwner[key] != province)
                {
                    shared.Add(key);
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
    public readonly record struct Link(int Province, int Kilometres);

    /// <summary>The neighbours of a province, sorted by number.</summary>
    public IReadOnlyList<Link> GetNeighbours(int province) => _links[province];

    /// <summary>Whether a province lies at the sea.</summary>
    public bool IsCoastal(int province) => _coastal[province];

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

    /// <summary>Distance between the centres of any two provinces as the crow flies. Good up to some thousand kilometres.</summary>
    public int GetDirectDistance(int from, int to) => Distance(_centres[from], _centres[to]);

    /// <summary>Finds the shortest way through provinces that may be entered. Equal ways are decided by province number.</summary>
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
                var distance = distances[current] + link.Kilometres;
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

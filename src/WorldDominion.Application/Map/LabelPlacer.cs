using WorldDominion.Contracts;

namespace WorldDominion.Application.Map;

/// <summary>Where a name fits on the map, in map coordinates of <see cref="MapProjection"/>.</summary>
/// <param name="X">Centre of the free line.</param>
/// <param name="Y">Height of the free line.</param>
/// <param name="Width">Width of the free line.</param>
public readonly record struct LabelAnchor(double X, double Y, double Width);

/// <summary>Finds the longest horizontal line inside an area, so that its name does not end up in a neighbour or at sea.</summary>
public static class LabelPlacer
{
    private const int Rows = 24;

    /// <summary>Lines of neighbouring provinces that are closer than this many units belong together.</summary>
    private const double Tolerance = 1;

    /// <summary>Places the name of an area that consists of one or more polygons.</summary>
    /// <exception cref="ArgumentException">There are no polygons.</exception>
    public static LabelAnchor Place(IReadOnlyCollection<MapPolygon> polygons)
    {
        ArgumentNullException.ThrowIfNull(polygons);
        ArgumentOutOfRangeException.ThrowIfZero(polygons.Count, nameof(polygons));
        double south = polygons.Min(polygon => polygon.Shell.Min(point => point.Latitude));
        double north = polygons.Max(polygon => polygon.Shell.Max(point => point.Latitude));
        var best = (West: 0.0, East: -1.0, Latitude: 0.0);
        for (var row = 0; row < Rows; row++)
        {
            // Points have whole numbers, so half a unit keeps the line away from them.
            var latitude = Math.Floor(south + ((row + 0.5) * (north - south) / Rows)) + 0.5;
            var end = double.NegativeInfinity;
            var start = 0.0;
            foreach (var (from, to) in polygons.SelectMany(polygon => Cut(polygon, latitude)).Order())
            {
                start = from > end + Tolerance ? from : start;
                end = Math.Max(end, to);
                if (end - start > best.East - best.West)
                {
                    best = (start, end, latitude);
                }
            }
        }

        var (x, y) = MapProjection.Project(
            (best.West + best.East) / 2 / GeoPoint.UnitsPerDegree, best.Latitude / GeoPoint.UnitsPerDegree);
        return new LabelAnchor(x, y, (best.East - best.West) / GeoPoint.UnitsPerDegree);
    }

    /// <summary>
    /// The polygons that hang together with the first one. Overseas territories must not pull the name of a country away.
    /// </summary>
    public static IReadOnlyCollection<MapPolygon> FindMainland(MapPolygon home, IEnumerable<MapPolygon> polygons)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(polygons);
        var byPoint = polygons.SelectMany(polygon => Points(polygon).Select(point => (point, polygon)))
            .ToLookup(pair => pair.point, pair => pair.polygon);
        var mainland = new HashSet<MapPolygon>(ReferenceEqualityComparer.Instance) { home };
        var open = new Queue<MapPolygon>([home]);
        while (open.TryDequeue(out var polygon))
        {
            foreach (var neighbour in Points(polygon).SelectMany(point => byPoint[point]))
            {
                if (mainland.Add(neighbour))
                {
                    open.Enqueue(neighbour);
                }
            }
        }

        return mainland;
    }

    /// <summary>Holes count as well: a capital often lies like an island inside the province around it.</summary>
    private static IEnumerable<GeoPoint> Points(MapPolygon polygon) =>
        polygon.Holes.Aggregate((IEnumerable<GeoPoint>)polygon.Shell, (points, hole) => points.Concat(hole));

    /// <summary>The parts of a line of latitude that lie inside the polygon.</summary>
    private static IEnumerable<(double From, double To)> Cut(MapPolygon polygon, double latitude)
    {
        var crossings = new List<double>();
        foreach (var ring in polygon.Holes.Prepend(polygon.Shell))
        {
            var previous = ring[^1];
            foreach (var current in ring)
            {
                if (current.Latitude > latitude != previous.Latitude > latitude)
                {
                    crossings.Add(previous.Longitude + ((latitude - previous.Latitude)
                        * (current.Longitude - (double)previous.Longitude) / (current.Latitude - previous.Latitude)));
                }

                previous = current;
            }
        }

        crossings.Sort();
        return crossings.Chunk(2).Select(pair => (pair[0], pair[1]));
    }
}

using WorldDominion.Contracts;

namespace WorldDominion.Application.Map;

/// <summary>
/// Finds the province at a position. A grid of one-degree cells limits the exact test to the few polygons nearby.
/// </summary>
public sealed class ProvinceLocator
{
    private const int Columns = 360;
    private const int Rows = 180;

    private readonly List<Entry>?[] _cells = new List<Entry>?[Columns * Rows];

    /// <summary>Builds the index.</summary>
    public ProvinceLocator(IEnumerable<ProvinceGeometry> geometries)
    {
        ArgumentNullException.ThrowIfNull(geometries);
        foreach (var geometry in geometries)
        {
            foreach (var polygon in geometry.Polygons)
            {
                Add(new Entry(geometry.Province, polygon));
            }
        }
    }

    /// <summary>The province at the position, or null on water.</summary>
    public ProvinceId? Find(GeoPoint point)
    {
        if (Math.Abs(point.Longitude) > 180 * GeoPoint.UnitsPerDegree || Math.Abs(point.Latitude) > 90 * GeoPoint.UnitsPerDegree)
        {
            return null;
        }

        foreach (var entry in _cells[(Row(point.Latitude) * Columns) + Column(point.Longitude)] ?? [])
        {
            if (Contains(entry.Polygon, point))
            {
                return entry.Province;
            }
        }

        return null;
    }

    private void Add(Entry entry)
    {
        var shell = entry.Polygon.Shell;
        var (west, east) = (shell.Min(point => point.Longitude), shell.Max(point => point.Longitude));
        var (south, north) = (shell.Min(point => point.Latitude), shell.Max(point => point.Latitude));
        for (var row = Row(south); row <= Row(north); row++)
        {
            for (var column = Column(west); column <= Column(east); column++)
            {
                (_cells[(row * Columns) + column] ??= []).Add(entry);
            }
        }
    }

    private static int Column(int longitude) =>
        Math.Min(Columns - 1, (longitude + (180 * GeoPoint.UnitsPerDegree)) / GeoPoint.UnitsPerDegree);

    private static int Row(int latitude) =>
        Math.Min(Rows - 1, (latitude + (90 * GeoPoint.UnitsPerDegree)) / GeoPoint.UnitsPerDegree);

    /// <summary>Whether a point lies inside of a polygon and in none of its holes.</summary>
    internal static bool Contains(MapPolygon polygon, GeoPoint point)
    {
        // Every ring crossed flips the side, so holes need no special treatment.
        var inside = Crosses(polygon.Shell, point);
        foreach (var hole in polygon.Holes)
        {
            inside ^= Crosses(hole, point);
        }

        return inside;
    }

    /// <summary>Whether a ray to the east crosses the ring an odd number of times. Integer arithmetic keeps it exact.</summary>
    private static bool Crosses(IReadOnlyList<GeoPoint> ring, GeoPoint point)
    {
        var odd = false;
        var previous = ring[^1];
        for (var i = 0; i < ring.Count; i++)
        {
            var current = ring[i];
            if (current.Latitude > point.Latitude != previous.Latitude > point.Latitude)
            {
                var side = ((long)(previous.Longitude - current.Longitude) * (point.Latitude - current.Latitude))
                    - ((long)(point.Longitude - current.Longitude) * (previous.Latitude - current.Latitude));
                if (side > 0 == previous.Latitude > current.Latitude && side != 0)
                {
                    odd = !odd;
                }
            }

            previous = current;
        }

        return odd;
    }

    private sealed record Entry(ProvinceId Province, MapPolygon Polygon);
}

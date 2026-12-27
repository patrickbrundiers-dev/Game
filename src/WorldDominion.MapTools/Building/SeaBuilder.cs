using WorldDominion.Contracts;

namespace WorldDominion.MapTools.Building;

/// <summary>Finds out which provinces lie at which sea zone.</summary>
internal static class SeaBuilder
{
    /// <summary>Shorter coasts, in degrees, are gaps in the source data or too small for a harbour of their own.</summary>
    private const double ShortestCoast = 0.1;

    /// <summary>The map ends here, which is no coast.</summary>
    private const int MapEdge = 180 * GeoPoint.UnitsPerDegree;

    public static SeaZoneDefinition[] Build(IReadOnlyList<SourceSea> seas, IReadOnlyList<ProvinceGeometry> geometries)
    {
        var zones = seas.Select(sea => sea.Rings.Select(ring => ring.Select(ToPoint).ToArray()).ToArray()).ToArray();
        var coasts = seas.Select(_ => new SortedDictionary<ProvinceId, double>()).ToArray();
        foreach (var (from, to, province) in FindCoasts(geometries))
        {
            var (x, y) = ((from.Longitude + (double)to.Longitude) / 2, (from.Latitude + (double)to.Latitude) / 2);
            var zone = Array.FindIndex(zones, rings => Array.Exists(rings, ring => Contains(ring, x, y)));
            if (zone >= 0)
            {
                coasts[zone][province] = coasts[zone].GetValueOrDefault(province)
                    + (double.Hypot(to.Longitude - from.Longitude, to.Latitude - from.Latitude) / GeoPoint.UnitsPerDegree);
            }
        }

        // The coast of a small island is short, but it is all the coast there is.
        var longest = coasts.SelectMany(zone => zone).GroupBy(entry => entry.Key)
            .ToDictionary(group => group.Key, group => group.Max(entry => entry.Value));
        return [.. seas.Select((sea, i) => new SeaZoneDefinition(
            new(sea.Id),
            sea.Name,
            ToPoint(sea.Centre),
            [.. zones[i].Select(ring => new MapPolygon(ring, []))],
            [.. sea.Links.Select(link => new SeaZoneId(link)).Order()],
            [.. coasts[i].Where(entry => entry.Value >= ShortestCoast || IsSmallIsland(entry.Key)).Select(entry => entry.Key)]))];

        bool IsSmallIsland(ProvinceId province) =>
            longest[province] < ShortestCoast && !HasNeighbours(geometries, province);
    }

    /// <summary>All edges that only one province has.</summary>
    private static IEnumerable<(GeoPoint From, GeoPoint To, ProvinceId Province)> FindCoasts(IReadOnlyList<ProvinceGeometry> geometries)
    {
        var edges = new Dictionary<(GeoPoint, GeoPoint), (ProvinceId Province, int Count)>();
        foreach (var geometry in geometries)
        {
            foreach (var (from, to) in EdgesOf(geometry))
            {
                var key = Key(from, to);
                edges[key] = (geometry.Province, edges.GetValueOrDefault(key).Count + 1);
            }
        }

        return edges.Where(edge => edge.Value.Count == 1
                && !(Math.Abs(edge.Key.Item1.Longitude) == MapEdge && Math.Abs(edge.Key.Item2.Longitude) == MapEdge))
            .Select(edge => (edge.Key.Item1, edge.Key.Item2, edge.Value.Province));
    }

    private static bool HasNeighbours(IReadOnlyList<ProvinceGeometry> geometries, ProvinceId province)
    {
        var own = EdgesOf(geometries.First(geometry => geometry.Province == province)).Select(edge => Key(edge.From, edge.To)).ToHashSet();
        return geometries.Any(other => other.Province != province && EdgesOf(other).Any(edge => own.Contains(Key(edge.From, edge.To))));
    }

    private static IEnumerable<(GeoPoint From, GeoPoint To)> EdgesOf(ProvinceGeometry geometry) => geometry.Polygons
        .SelectMany(polygon => polygon.Holes.Append(polygon.Shell))
        .SelectMany(ring => ring.Select((point, i) => (point, ring[(i + 1) % ring.Count])));

    private static (GeoPoint, GeoPoint) Key(GeoPoint a, GeoPoint b) =>
        (a.Longitude, a.Latitude).CompareTo((b.Longitude, b.Latitude)) < 0 ? (a, b) : (b, a);

    private static bool Contains(GeoPoint[] ring, double x, double y)
    {
        var inside = false;
        for (var (i, j) = (0, ring.Length - 1); i < ring.Length; j = i++)
        {
            if (ring[i].Latitude > y != ring[j].Latitude > y
                && x < ((ring[j].Longitude - ring[i].Longitude) * (y - ring[i].Latitude) / (ring[j].Latitude - ring[i].Latitude)) + ring[i].Longitude)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static GeoPoint ToPoint(double[] position) => new(
        (int)Math.Round(position[0] * GeoPoint.UnitsPerDegree), (int)Math.Round(position[1] * GeoPoint.UnitsPerDegree));
}

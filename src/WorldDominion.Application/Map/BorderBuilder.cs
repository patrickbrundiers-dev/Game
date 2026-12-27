using WorldDominion.Contracts;

namespace WorldDominion.Application.Map;

/// <summary>Finds out for every edge of the provinces whether it is a coast, a province border or a country border.</summary>
public static class BorderBuilder
{
    /// <summary>
    /// Returns each edge once. Neighbouring provinces must share the same points, which the map build guarantees.
    /// The cut at 180° longitude is left out because it is no real border.
    /// </summary>
    public static IReadOnlyList<BorderSegment> Build(
        IEnumerable<ProvinceGeometry> geometries, Func<ProvinceId, CountryId> ownerOf)
    {
        ArgumentNullException.ThrowIfNull(geometries);
        ArgumentNullException.ThrowIfNull(ownerOf);
        var positions = new Dictionary<(GeoPoint, GeoPoint), int>();
        var owners = new List<CountryId>();
        var segments = new List<BorderSegment>();
        foreach (var geometry in geometries)
        {
            var owner = ownerOf(geometry.Province);
            foreach (var ring in geometry.Polygons.SelectMany(polygon => polygon.Holes.Prepend(polygon.Shell)))
            {
                var from = ring[^1];
                foreach (var to in ring)
                {
                    AddEdge(from, to, owner);
                    from = to;
                }
            }
        }

        return segments;

        void AddEdge(GeoPoint from, GeoPoint to, CountryId owner)
        {
            if (from.Longitude == to.Longitude && Math.Abs(from.Longitude) == 180 * GeoPoint.UnitsPerDegree)
            {
                return;
            }

            var key = (from.Longitude, from.Latitude).CompareTo((to.Longitude, to.Latitude)) < 0 ? (from, to) : (to, from);
            if (positions.TryAdd(key, segments.Count))
            {
                segments.Add(new BorderSegment(from, to, BorderKind.Coast));
                owners.Add(owner);
                return;
            }

            var index = positions[key];
            segments[index] = segments[index] with
            {
                Kind = owners[index] == owner ? BorderKind.Province : BorderKind.Country,
            };
        }
    }
}

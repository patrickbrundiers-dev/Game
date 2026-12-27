using WorldDominion.Contracts;

namespace WorldDominion.Application.Map;

/// <summary>
/// Knows every edge of the provinces and the provinces on both sides. Finding them takes a while and happens once,
/// so that country borders can be drawn anew whenever a province changes hands.
/// </summary>
public sealed class BorderMap
{
    private const int NoProvince = -1;

    private readonly ProvinceId[] _provinces;
    private readonly List<(GeoPoint From, GeoPoint To, int First, int Second)> _edges = [];

    /// <summary>
    /// Collects all edges. Neighbouring provinces must share the same points, which the map build guarantees.
    /// The cut at 180° longitude is left out because it is no real border.
    /// </summary>
    public BorderMap(IEnumerable<ProvinceGeometry> geometries)
    {
        ArgumentNullException.ThrowIfNull(geometries);
        ProvinceGeometry[] all = [.. geometries];
        _provinces = [.. all.Select(geometry => geometry.Province)];
        var positions = new Dictionary<(GeoPoint, GeoPoint), int>();
        for (var province = 0; province < all.Length; province++)
        {
            foreach (var ring in all[province].Polygons.SelectMany(polygon => polygon.Holes.Prepend(polygon.Shell)))
            {
                var from = ring[^1];
                foreach (var to in ring)
                {
                    AddEdge(from, to, province);
                    from = to;
                }
            }
        }

        void AddEdge(GeoPoint from, GeoPoint to, int province)
        {
            if (from.Longitude == to.Longitude && Math.Abs(from.Longitude) == 180 * GeoPoint.UnitsPerDegree)
            {
                return;
            }

            var key = (from.Longitude, from.Latitude).CompareTo((to.Longitude, to.Latitude)) < 0 ? (from, to) : (to, from);
            if (positions.TryAdd(key, _edges.Count))
            {
                _edges.Add((from, to, province, NoProvince));
            }
            else
            {
                var index = positions[key];
                _edges[index] = _edges[index] with { Second = province };
            }
        }
    }

    /// <summary>Returns every edge once.</summary>
    /// <param name="countryOf">The country that counts for a province.</param>
    public IReadOnlyList<BorderSegment> GetAll(Func<ProvinceId, CountryId> countryOf)
    {
        ArgumentNullException.ThrowIfNull(countryOf);
        CountryId[] countries = [.. _provinces.Select(countryOf)];
        return [.. _edges.Select(edge => new BorderSegment(edge.From, edge.To, edge.Second == NoProvince
            ? BorderKind.Coast
            : countries[edge.First] == countries[edge.Second] ? BorderKind.Province : BorderKind.Country))];
    }

    /// <summary>Returns only the borders between countries, which is much faster.</summary>
    /// <param name="countryOf">The country that counts for a province.</param>
    public IReadOnlyList<BorderSegment> GetCountryBorders(Func<ProvinceId, CountryId> countryOf)
    {
        ArgumentNullException.ThrowIfNull(countryOf);
        CountryId[] countries = [.. _provinces.Select(countryOf)];
        return [.. _edges
            .Where(edge => edge.Second != NoProvince && countries[edge.First] != countries[edge.Second])
            .Select(edge => new BorderSegment(edge.From, edge.To, BorderKind.Country))];
    }
}

using WorldDominion.Contracts;

namespace WorldDominion.Application.Map;

/// <summary>
/// The one place that turns geographic positions into flat map coordinates (Miller cylindrical projection).
/// X runs from -180 to 180 to the east. Y grows to the south, as on screen, and is about ±132 at the poles.
/// </summary>
public static class MapProjection
{
    /// <summary>Projects a position.</summary>
    public static (double X, double Y) Project(GeoPoint point) => Project(
        (double)point.Longitude / GeoPoint.UnitsPerDegree,
        (double)point.Latitude / GeoPoint.UnitsPerDegree);

    /// <summary>Projects a position given in degrees.</summary>
    public static (double X, double Y) Project(double longitude, double latitude) => (
        longitude,
        -double.RadiansToDegrees(1.25 * Math.Log(Math.Tan((Math.PI / 4) + (0.4 * double.DegreesToRadians(latitude))))));

    /// <summary>Finds the position for map coordinates, or null outside the world.</summary>
    public static GeoPoint? Unproject(double x, double y)
    {
        var latitude = double.RadiansToDegrees(2.5 * (Math.Atan(Math.Exp(-0.8 * double.DegreesToRadians(y))) - (Math.PI / 4)));
        return Math.Abs(x) <= 180 && Math.Abs(latitude) <= 90
            ? new GeoPoint(
                (int)Math.Round(x * GeoPoint.UnitsPerDegree),
                (int)Math.Round(latitude * GeoPoint.UnitsPerDegree))
            : null;
    }
}

using System.Buffers.Binary;
using WorldDominion.Contracts;

namespace WorldDominion.Infrastructure.Persistence;

/// <summary>
/// Compact form of polygons in the database. Little-endian 32-bit integers: number of polygons, then for each polygon
/// its number of rings (shell first), then for each ring its number of points and the points as longitude and latitude.
/// </summary>
internal static class PolygonBlob
{
    public static byte[] Write(IReadOnlyList<MapPolygon> polygons)
    {
        var numbers = new List<int> { polygons.Count };
        foreach (var polygon in polygons)
        {
            numbers.Add(polygon.Holes.Count + 1);
            foreach (var ring in polygon.Holes.Prepend(polygon.Shell))
            {
                numbers.Add(ring.Count);
                foreach (var point in ring)
                {
                    numbers.Add(point.Longitude);
                    numbers.Add(point.Latitude);
                }
            }
        }

        var bytes = new byte[numbers.Count * sizeof(int)];
        for (var i = 0; i < numbers.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * sizeof(int)), numbers[i]);
        }

        return bytes;
    }

    public static MapPolygon[] Read(byte[] bytes)
    {
        var position = 0;
        var polygons = new MapPolygon[Next()];
        for (var i = 0; i < polygons.Length; i++)
        {
            var rings = new GeoPoint[Next()][];
            for (var r = 0; r < rings.Length; r++)
            {
                rings[r] = new GeoPoint[Next()];
                for (var p = 0; p < rings[r].Length; p++)
                {
                    var longitude = Next();
                    rings[r][p] = new GeoPoint(longitude, Next());
                }
            }

            polygons[i] = new MapPolygon(rings[0], rings[1..]);
        }

        return polygons;

        int Next()
        {
            var value = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(position));
            position += sizeof(int);
            return value;
        }
    }
}

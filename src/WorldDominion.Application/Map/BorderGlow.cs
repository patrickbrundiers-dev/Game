using WorldDominion.Contracts;

namespace WorldDominion.Application.Map;

/// <summary>
/// Tells for every point of a grid over the world how close the next border or coast is. The map shows the colour of a
/// country strongly there and lets the terrain show through elsewhere. The provinces are drawn into the grid once, after
/// that it can be calculated on another thread whenever provinces change hands.
/// </summary>
public sealed class BorderGlow
{
    /// <summary>Distance in degrees at which the glow has fallen to about a third.</summary>
    private const double Reach = 0.62;

    /// <summary>Distances are counted in one byte, which is enough for this many columns.</summary>
    private const int LargestWidth = 7200;

    private const int Straight = 5;
    private const int Diagonal = 7;

    private readonly short[] _provinces;
    private readonly byte[] _falloff;

    /// <summary>Draws the provinces into the grid.</summary>
    /// <param name="geometries">All provinces. Their position in this list is their number.</param>
    /// <param name="width">Number of columns for the whole world.</param>
    /// <param name="top">Northern edge in map coordinates.</param>
    /// <param name="bottom">Southern edge in map coordinates.</param>
    public BorderGlow(IReadOnlyList<ProvinceGeometry> geometries, int width, double top, double bottom)
    {
        ArgumentNullException.ThrowIfNull(geometries);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 3);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, LargestWidth);
        var scale = width / 360.0;
        Width = width;
        Height = Math.Max(3, (int)Math.Round((bottom - top) * scale));
        _provinces = new short[Width * Height];
        Array.Fill(_provinces, (short)-1);

        // Smaller polygons lie on top, which fills holes with their contents.
        var shapes = geometries
            .SelectMany((geometry, number) => geometry.Polygons.Select(polygon => (Number: (short)number, Points: Project(polygon.Shell))))
            .OrderByDescending(shape => BoundingArea(shape.Points));
        foreach (var (number, points) in shapes)
        {
            Fill(number, points);
        }

        _falloff = [.. Enumerable.Range(0, (int)(4 * Reach * scale * Straight) + 1)
            .Select(steps => (byte)Math.Round(255 * Math.Exp(-Math.Pow(steps / (Reach * scale * Straight), 1.4))))];

        (double X, double Y)[] Project(IReadOnlyList<GeoPoint> ring) => [.. ring.Select(point =>
        {
            var (x, y) = MapProjection.Project(point);
            return ((x + 180) * scale, (y - top) * scale);
        })];
    }

    /// <summary>Number of columns.</summary>
    public int Width { get; }

    /// <summary>Number of rows.</summary>
    public int Height { get; }

    /// <summary>Calculates the glow, row by row from the north west: 255 at a border, 0 far away from any.</summary>
    /// <param name="owners">A number for the owner of each province. Between provinces with the same number there is no border.</param>
    public byte[] Calculate(IReadOnlyList<int> owners)
    {
        ArgumentNullException.ThrowIfNull(owners);
        var limit = Math.Min(_falloff.Length - 1, byte.MaxValue);
        var steps = new byte[_provinces.Length];
        for (var i = 0; i < steps.Length; i++)
        {
            var own = OwnerAt(i);
            var isBorder = ((i + 1) % Width != 0 && OwnerAt(i + 1) != own) || (i + Width < steps.Length && OwnerAt(i + Width) != own);
            steps[i] = (byte)(isBorder ? 0 : limit);
        }

        // Two passes over the grid carry the distance on, first to the south east, then back to the north west.
        for (var y = 1; y < Height; y++)
        {
            for (var x = 1; x < Width - 1; x++)
            {
                var i = (y * Width) + x;
                var near = Math.Min(steps[i - 1], steps[i - Width]) + Straight;
                var far = Math.Min(steps[i - Width - 1], steps[i - Width + 1]) + Diagonal;
                steps[i] = (byte)Math.Min(steps[i], Math.Min(near, far));
            }
        }

        for (var y = Height - 2; y >= 0; y--)
        {
            for (var x = Width - 2; x > 0; x--)
            {
                var i = (y * Width) + x;
                var near = Math.Min(steps[i + 1], steps[i + Width]) + Straight;
                var far = Math.Min(steps[i + Width + 1], steps[i + Width - 1]) + Diagonal;
                steps[i] = (byte)Math.Min(steps[i], Math.Min(near, far));
            }
        }

        for (var i = 0; i < steps.Length; i++)
        {
            steps[i] = _falloff[steps[i]];
        }

        return steps;

        int OwnerAt(int i) => _provinces[i] < 0 ? -1 : owners[_provinces[i]];
    }

    /// <summary>Fills all cells whose centre lies in the ring, line by line.</summary>
    private void Fill(short number, (double X, double Y)[] ring)
    {
        var first = Math.Max(0, (int)Math.Ceiling(ring.Min(point => point.Y) - 0.5));
        var last = Math.Min(Height - 1, (int)Math.Floor(ring.Max(point => point.Y) - 0.5));
        if (last < first)
        {
            return;
        }

        var crossings = new List<double>[last - first + 1];
        for (var i = 0; i < ring.Length; i++)
        {
            var (from, to) = (ring[i], ring[(i + 1) % ring.Length]);
            if (from.Y > to.Y)
            {
                (from, to) = (to, from);
            }

            // A row belongs to an edge from its upper end up to, but not including, its lower end.
            var start = Math.Max(first, (int)Math.Ceiling(from.Y - 0.5));
            for (var y = start; y <= last && y + 0.5 < to.Y; y++)
            {
                (crossings[y - first] ??= []).Add(from.X + ((to.X - from.X) * (y + 0.5 - from.Y) / (to.Y - from.Y)));
            }
        }

        for (var row = 0; row < crossings.Length; row++)
        {
            if (crossings[row] is not { } line)
            {
                continue;
            }

            line.Sort();
            for (var i = 0; i + 1 < line.Count; i += 2)
            {
                var west = Math.Max(0, (int)Math.Ceiling(line[i] - 0.5));
                var east = Math.Min(Width, (int)Math.Ceiling(line[i + 1] - 0.5));
                if (east > west)
                {
                    Array.Fill(_provinces, number, ((row + first) * Width) + west, east - west);
                }
            }
        }
    }

    private static double BoundingArea((double X, double Y)[] points) =>
        (points.Max(point => point.X) - points.Min(point => point.X)) * (points.Max(point => point.Y) - points.Min(point => point.Y));
}

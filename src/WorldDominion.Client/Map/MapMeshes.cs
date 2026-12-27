using Godot;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>Turns map geometry into meshes. Whole layers are one mesh, so the map needs only a handful of draw calls.</summary>
internal static class MapMeshes
{
    /// <summary>Filled areas, each with its own colour. Smaller polygons lie on top, which fills holes with their contents.</summary>
    /// <param name="areas">The areas.</param>
    /// <param name="keepOrder">Whether later polygons lie on top instead.</param>
    public static ArrayMesh Fill(IEnumerable<(MapPolygon Polygon, Color Color)> areas, bool keepOrder = false)
    {
        var vertices = new List<Vector2>();
        var colors = new List<Color>();
        var indices = new List<int>();
        var shapes = areas.Select(area => (Points: Project(area.Polygon.Shell), area.Color))
            .OrderByDescending(shape => keepOrder ? 0 : BoundingArea(shape.Points));
        foreach (var (points, color) in shapes)
        {
            indices.AddRange(Triangulate(points).Select(index => index + vertices.Count));
            vertices.AddRange(points);
            colors.AddRange(Enumerable.Repeat(color, points.Length));
        }

        return Create(vertices, colors, null, indices);
    }

    /// <summary>
    /// Lines as thin quads. The direction to the side is stored in UV and scaled by the shader,
    /// so lines keep their width on screen at every zoom level.
    /// </summary>
    public static ArrayMesh Lines(IEnumerable<BorderSegment> segments)
    {
        var vertices = new List<Vector2>();
        var sides = new List<Vector2>();
        var indices = new List<int>();
        foreach (var segment in segments)
        {
            var from = Project(segment.From);
            var to = Project(segment.To);
            var side = (to - from).Orthogonal().Normalized();
            var first = vertices.Count;
            vertices.AddRange([from, from, to, to]);
            sides.AddRange([side, -side, side, -side]);
            indices.AddRange([first, first + 1, first + 2, first + 2, first + 1, first + 3]);
        }

        return Create(vertices, null, sides, indices);
    }

    public static ArrayMesh Create(IReadOnlyCollection<Vector2> vertices, IReadOnlyCollection<Color>? colors, IReadOnlyCollection<Vector2>? uv, IReadOnlyCollection<int> indices)
    {
        var mesh = new ArrayMesh();
        if (indices.Count == 0)
        {
            return mesh;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        if (colors is not null)
        {
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
        }

        if (uv is not null)
        {
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        }

        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    public static Vector2 Project(GeoPoint point)
    {
        var (x, y) = MapProjection.Project(point);
        return new Vector2((float)x, (float)y);
    }

    public static Vector2[] Project(IReadOnlyList<GeoPoint> ring) => [.. ring.Select(Project)];

    public static int[] Triangulate(Vector2[] points)
    {
        var triangles = Geometry2D.TriangulatePolygon(points);
        if (triangles.Length == 0)
        {
            GD.PushWarning($"A polygon with {points.Length} points could not be triangulated.");
        }

        return triangles;
    }

    public static float BoundingArea(Vector2[] points) =>
        (points.Max(point => point.X) - points.Min(point => point.X))
        * (points.Max(point => point.Y) - points.Min(point => point.Y));
}

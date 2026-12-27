using Godot;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// The filled areas of all provinces. Cutting them into triangles is slow and happens once, colouring them is fast.
/// Smaller polygons lie on top, which fills holes with their contents.
/// </summary>
internal sealed class ProvinceFill
{
    private readonly List<Vector2> _vertices = [];
    private readonly List<int> _indices = [];
    private readonly List<(ProvinceId Province, int Count)> _parts = [];

    public ProvinceFill(IEnumerable<ProvinceGeometry> geometries)
    {
        var shapes = geometries
            .SelectMany(geometry => geometry.Polygons.Select(polygon => (geometry.Province, Points: MapMeshes.Project(polygon.Shell))))
            .OrderByDescending(shape => MapMeshes.BoundingArea(shape.Points));
        foreach (var (province, points) in shapes)
        {
            _indices.AddRange(MapMeshes.Triangulate(points).Select(index => index + _vertices.Count));
            _vertices.AddRange(points);
            _parts.Add((province, points.Length));
        }
    }

    /// <summary>Colours every province.</summary>
    public ArrayMesh CreateMesh(Func<ProvinceId, Color> colorOf)
    {
        var colors = new List<Color>(_vertices.Count);
        foreach (var (province, count) in _parts)
        {
            colors.AddRange(Enumerable.Repeat(colorOf(province), count));
        }

        return MapMeshes.Create(_vertices, colors, null, _indices);
    }
}

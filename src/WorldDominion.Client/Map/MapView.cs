using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>Draws the world map and reports clicks on provinces.</summary>
public partial class MapView : Node2D
{
    private const float ClickTolerance = 6f;

    // Province borders are noise while the whole world is visible.
    private const float ProvinceBorderZoom = 10f;

    private static readonly Color SelectedCountryColor = new(1f, 1f, 1f, 0.16f);
    private static readonly Color SelectedProvinceColor = new(1f, 0.85f, 0.25f, 0.55f);
    private static readonly Color LakeColor = new("274863");

    private readonly List<(ShaderMaterial Material, float PixelWidth)> _lines = [];
    private GameSession? _session;
    private MapCamera _camera = null!;
    private MeshInstance2D _provinceBorders = null!;
    private MeshInstance2D _selectedCountry = null!;
    private MeshInstance2D _selectedProvince = null!;
    private Vector2? _pressedAt;

    /// <summary>Raised on a click. The value is null when water was clicked.</summary>
    public event Action<ProvinceId?>? ProvinceClicked;

    /// <summary>The camera of this map.</summary>
    public MapCamera Camera => _camera;

    public override void _Ready() => _camera = GetNode<MapCamera>("Camera");

    /// <summary>Builds all layers for a session.</summary>
    public void ShowSession(GameSession session)
    {
        _session = session;
        var colors = session.Countries.ToDictionary(country => country.Id, country => Color.Color8(
            (byte)(country.ColorRgb >> 16), (byte)(country.ColorRgb >> 8), (byte)country.ColorRgb));

        AddLayer(MapMeshes.Fill(session.Geometries.SelectMany(geometry =>
        {
            var color = colors[session.GetProvince(geometry.Province).Owner];
            return geometry.Polygons.Select(polygon => (polygon, color));
        })));
        _selectedCountry = AddLayer(new ArrayMesh());
        _selectedProvince = AddLayer(new ArrayMesh());
        AddLayer(MapMeshes.Fill(session.Lakes.Select(lake => (lake, LakeColor))));

        var borders = session.GetBorders().ToLookup(segment => segment.Kind);
        _provinceBorders = AddLines(borders[BorderKind.Province], new Color(0f, 0f, 0f, 0.35f), 1f);
        AddLines(borders[BorderKind.Coast], new Color("0d1b28"), 1.2f);
        AddLines(borders[BorderKind.Country], new Color("14100c"), 2.4f);

        _camera.ViewChanged += UpdateLineWidths;
        _camera.SetWorld(WorldArea());
    }

    /// <summary>Highlights a province and its country, or nothing.</summary>
    public void Select(ProvinceId? province)
    {
        if (_session is null)
        {
            return;
        }

        if (province is not { } id)
        {
            _selectedCountry.Mesh = new ArrayMesh();
            _selectedProvince.Mesh = new ArrayMesh();
            return;
        }

        var owner = _session.GetProvince(id).Owner;
        _selectedCountry.Mesh = MapMeshes.Fill(Shapes(
            geometry => _session.GetProvince(geometry.Province).Owner == owner, SelectedCountryColor));
        _selectedProvince.Mesh = MapMeshes.Fill(Shapes(geometry => geometry.Province == id, SelectedProvinceColor));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } click)
        {
            return;
        }

        if (click.Pressed)
        {
            _pressedAt = click.Position;
        }
        else if (_pressedAt is { } start && start.DistanceTo(click.Position) <= ClickTolerance)
        {
            _pressedAt = null;
            var position = GetCanvasTransform().AffineInverse() * click.Position;
            var point = MapProjection.Unproject(position.X, position.Y);
            ProvinceClicked?.Invoke(point is { } p ? _session?.FindProvince(p) : null);
        }
    }

    public override void _ExitTree() => _camera.ViewChanged -= UpdateLineWidths;

    private IEnumerable<(MapPolygon Polygon, Color Color)> Shapes(Func<ProvinceGeometry, bool> filter, Color color) =>
        _session!.Geometries.Where(filter).SelectMany(geometry => geometry.Polygons).Select(polygon => (polygon, color));

    private static Rect2 WorldArea()
    {
        // Antarctica is not part of the map, so the view ends south of Cape Horn.
        var (left, top) = MapProjection.Project(-180, 84);
        var (right, bottom) = MapProjection.Project(180, -60);
        return new Rect2((float)left, (float)top, (float)(right - left), (float)(bottom - top));
    }

    private MeshInstance2D AddLayer(ArrayMesh mesh)
    {
        var layer = new MeshInstance2D { Mesh = mesh };
        AddChild(layer);
        return layer;
    }

    private MeshInstance2D AddLines(IEnumerable<BorderSegment> segments, Color color, float pixelWidth)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Map/map_line.gdshader") };
        material.SetShaderParameter("line_color", color);
        _lines.Add((material, pixelWidth));
        var layer = AddLayer(MapMeshes.Lines(segments));
        layer.Material = material;
        return layer;
    }

    private void UpdateLineWidths()
    {
        var zoom = _camera.Zoom.X;
        _provinceBorders.Visible = zoom >= ProvinceBorderZoom;
        foreach (var (material, pixelWidth) in _lines)
        {
            material.SetShaderParameter("half_width", pixelWidth / 2 / zoom);
        }
    }
}

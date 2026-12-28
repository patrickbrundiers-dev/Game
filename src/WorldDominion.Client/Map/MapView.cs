using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>A click on the map.</summary>
/// <param name="Position">Where on the screen.</param>
/// <param name="Place">The province or sea zone there, or null.</param>
/// <param name="IsOrder">Whether the right button was used, which gives orders.</param>
/// <param name="Extends">Whether Shift was held, which adds to the selection.</param>
public readonly record struct MapClick(Vector2 Position, PlaceId? Place, bool IsOrder, bool Extends);

/// <summary>Draws the world map and reports clicks on provinces and sea zones.</summary>
public partial class MapView : Node2D
{
    /// <summary>Layers that are also part of the small map of the world.</summary>
    public const uint MinimapLayer = 1;

    /// <summary>Lines and selections. The small map does without them.</summary>
    private const uint MainMapLayer = 2;

    private const float ClickTolerance = 6f;

    // Province borders are noise while the whole world is visible.
    private const float ProvinceBorderZoom = 10f;

    /// <summary>Lines get thinner below this zoom, otherwise they would cover small countries.</summary>
    private const float FullLineZoom = 30f;
    private const float LeastLineShare = 0.5f;

    /// <summary>Occupied provinces show the colour of the occupier with this much of the owner's.</summary>
    private const float OwnerShareIfOccupied = 0.35f;

    private static readonly Color SelectedCountryColor = new(1f, 0.95f, 0.8f, 0.10f);
    private static readonly Color SelectedProvinceColor = new(1f, 0.82f, 0.3f, 0.38f);
    private static readonly Color SelectedSeaColor = new("5f9ab8", 0.45f);
    private static readonly Color ClosedSeaColor = new("8a2f2c", 0.42f);

    /// <summary>Neighbouring sea zones get slightly different shades, so no lines are needed.</summary>
    private static readonly Color[] SeaColors =
        [new("0a1c2a", 0f), new("6f9fb0", 0.035f), new("04121d", 0.09f), new("6f9fb0", 0.018f), new("04121d", 0.045f)];
    private static readonly Color LakeColor = new("2f5668");

    private readonly List<(ShaderMaterial Material, float PixelWidth)> _lines = [];
    private MapTerrain _terrain = null!;
    private GameSession? _session;
    private MapCamera _camera = null!;
    private MeshInstance2D _provinceBorders = null!;
    private MeshInstance2D _countryBorders = null!;
    private MeshInstance2D _countryBorderShadows = null!;
    private MeshInstance2D _provinces = null!;
    private ProvinceFill _fill = null!;
    private PlaceId? _selected;
    private MeshInstance2D _seas = null!;
    private Dictionary<SeaZoneId, Color> _seaColors = [];
    private SeaZoneId[] _closedSeas = [];
    private MeshInstance2D _selectedCountry = null!;
    private MeshInstance2D _selectedProvince = null!;
    private MeshInstance2D _awards = null!;
    private Vector2? _pressedAt;

    /// <summary>Raised when the map was clicked, not when it was dragged.</summary>
    public event Action<MapClick>? Clicked;

    /// <summary>Raised when the colours of countries on the map have changed.</summary>
    public event Action? Repainted;

    /// <summary>The camera of this map.</summary>
    public MapCamera Camera => _camera;

    public override void _Ready() => _camera = GetNode<MapCamera>("Camera");

    /// <summary>Shows a session. The layers are only built once, because all sessions have the same provinces.</summary>
    public void ShowSession(GameSession session)
    {
        var isFirst = _session is null;
        _session = session;
        if (isFirst)
        {
            BuildLayers(session);
        }

        Select(null);
        Refresh();
    }

    /// <summary>Must be called when provinces have changed hands.</summary>
    public void Refresh()
    {
        var colors = _session!.Countries.ToDictionary(country => country.Id, ColorOf);
        _provinces.Mesh = _fill.CreateMesh(id =>
        {
            var province = _session.GetProvince(id);
            return province.Owner == province.Controller
                ? colors[province.Owner]
                : colors[province.Controller].Lerp(colors[province.Owner], OwnerShareIfOccupied).Darkened(0.12f);
        });
        _countryBorders.Mesh = _countryBorderShadows.Mesh = MapMeshes.Lines(_session.GetCountryBorders());
        _terrain.Refresh(_session);
        Select(_selected);
    }

    /// <summary>Marks the sea zones where enemies are stronger. Cheap if nothing has changed.</summary>
    public void RefreshSeas()
    {
        SeaZoneId[] closed = [.. _session!.Seas.Select(zone => zone.Id).Where(id => _session.GetSeaZone(id).IsClosed)];
        if (!closed.SequenceEqual(_closedSeas))
        {
            _closedSeas = closed;
            DrawSeas();
        }
    }

    /// <summary>Paints the provinces of a peace conference in the colours of those who will get them, or none.</summary>
    public void ShowDraft(PeaceDraft? draft)
    {
        if (draft is null)
        {
            _awards.Mesh = new ArrayMesh();
            return;
        }

        var colors = draft.Recipients.Append(draft.Conference.Victor)
            .ToDictionary(country => country, country => new Color(ColorOf(_session!.GetCountry(country).Definition).Lightened(0.15f), 0.8f));
        var provinces = draft.Conference.Provinces.ToHashSet();
        _awards.Mesh = MapMeshes.Fill(_session!.Geometries.Where(geometry => provinces.Contains(geometry.Province))
            .SelectMany(geometry => geometry.Polygons.Select(polygon => (polygon, colors[draft.GetOwner(geometry.Province)]))));
    }

    /// <summary>The colour of a country on the map.</summary>
    public static Color ColorOf(CountryDefinition country) =>
        Color.Color8((byte)(country.ColorRgb >> 16), (byte)(country.ColorRgb >> 8), (byte)country.ColorRgb);

    /// <summary>Highlights a province and its country, a sea zone, or nothing.</summary>
    public void Select(PlaceId? place)
    {
        if (_session is null)
        {
            return;
        }

        var wasSea = _selected?.IsSea ?? false;
        _selected = place;
        if (wasSea || place is { IsSea: true })
        {
            DrawSeas();
        }

        if (place?.Province is not { } id)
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
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } click)
        {
            return;
        }

        if (click.Pressed)
        {
            _pressedAt = click.Position;
        }
        else if (_pressedAt is { } start && start.DistanceTo(click.Position) <= ClickTolerance)
        {
            // Moving the mouse further in between means dragging the map.
            _pressedAt = null;
            var position = GetCanvasTransform().AffineInverse() * click.Position;
            var point = MapProjection.Unproject(position.X, position.Y);
            Clicked?.Invoke(new MapClick(
                click.Position,
                point is { } p ? _session?.FindPlace(p) : null,
                click.ButtonIndex == MouseButton.Right,
                click.ShiftPressed));
        }
    }

    public override void _Process(double delta)
    {
        if (_session is not null && _terrain.Update())
        {
            Repainted?.Invoke();
        }
    }

    public override void _ExitTree() => _camera.ViewChanged -= UpdateLineWidths;

    private void BuildLayers(GameSession session)
    {
        _fill = new ProvinceFill(session.Geometries);
        _terrain = new MapTerrain(session, WorldArea());
        _seas = AddLayer(new ArrayMesh());
        _seas.Material = _terrain.Sea;
        _seaColors = ChooseSeaColors(session.Seas);
        DrawSeas();
        _provinces = AddLayer(new ArrayMesh());
        _provinces.Material = _terrain.Land;
        _selectedCountry = AddLayer(new ArrayMesh(), MainMapLayer);
        _selectedProvince = AddLayer(new ArrayMesh(), MainMapLayer);
        _awards = AddLayer(new ArrayMesh(), MainMapLayer);
        AddLayer(MapMeshes.Fill(session.Lakes.Select(lake => (lake, LakeColor))));

        // Province borders also run below the country borders, so they never have to be drawn again.
        var borders = session.GetBorders().ToLookup(segment => segment.Kind == BorderKind.Coast);
        _provinceBorders = AddLines(borders[false], new Color(0.07f, 0.065f, 0.04f, 0.42f), 1f);
        AddLines(borders[true], new Color("0b1418", 0.85f), 1.5f);
        _countryBorderShadows = AddLines([], new Color("0a0a08", 0.9f), 4.6f);
        _countryBorders = AddLines([], new Color("e8dcae"), 1.3f);

        _camera.ViewChanged += UpdateLineWidths;
        _camera.SetWorld(WorldArea());
        UpdateLineWidths();
    }

    private void DrawSeas() => _seas.Mesh = MapMeshes.Fill(
        _session!.Seas.Reverse().SelectMany(zone => zone.Shapes.Select(shape => (shape, ColorOf(zone.Id)))), keepOrder: true);

    private Color ColorOf(SeaZoneId zone)
    {
        var color = Array.IndexOf(_closedSeas, zone) >= 0 ? ClosedSeaColor : _seaColors[zone];
        return _selected?.Zone == zone ? SelectedSeaColor : color;
    }

    private static Dictionary<SeaZoneId, Color> ChooseSeaColors(IReadOnlyList<SeaZoneDefinition> seas)
    {
        var colors = new Dictionary<SeaZoneId, Color>();
        foreach (var zone in seas)
        {
            var used = zone.Links.Where(colors.ContainsKey).Select(link => colors[link]).ToHashSet();
            colors.Add(zone.Id, SeaColors.FirstOrDefault(color => !used.Contains(color), SeaColors[0]));
        }

        return colors;
    }

    private IEnumerable<(MapPolygon Polygon, Color Color)> Shapes(Func<ProvinceGeometry, bool> filter, Color color) =>
        _session!.Geometries.Where(filter).SelectMany(geometry => geometry.Polygons).Select(polygon => (polygon, color));

    /// <summary>The part of the world on the map. The terrain textures cover the same area.</summary>
    public static Rect2 WorldArea()
    {
        // Antarctica is not part of the map, so the view ends south of Cape Horn.
        var (left, top) = MapProjection.Project(-180, 84);
        var (right, bottom) = MapProjection.Project(180, -60);
        return new Rect2((float)left, (float)top, (float)(right - left), (float)(bottom - top));
    }

    private MeshInstance2D AddLayer(ArrayMesh mesh, uint visibleIn = MinimapLayer)
    {
        var layer = new MeshInstance2D { Mesh = mesh, VisibilityLayer = visibleIn };
        AddChild(layer);
        return layer;
    }

    private MeshInstance2D AddLines(IEnumerable<BorderSegment> segments, Color color, float pixelWidth)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Map/map_line.gdshader") };
        material.SetShaderParameter("line_color", color);
        _lines.Add((material, pixelWidth));
        var layer = AddLayer(MapMeshes.Lines(segments), MainMapLayer);
        layer.Material = material;
        return layer;
    }

    private void UpdateLineWidths()
    {
        var zoom = _camera.Zoom.X;
        var share = Mathf.Clamp(zoom / FullLineZoom, LeastLineShare, 1f);
        _provinceBorders.Visible = zoom >= ProvinceBorderZoom;
        foreach (var (material, pixelWidth) in _lines)
        {
            material.SetShaderParameter("half_width", pixelWidth * share / 2 / zoom);
        }
    }
}

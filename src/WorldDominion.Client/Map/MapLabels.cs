using Godot;
using WorldDominion.Application;
using WorldDominion.Application.Map;
using WorldDominion.Contracts;

namespace WorldDominion.Client.Map;

/// <summary>
/// Writes country names on the map, the names of the seas, and province names when zoomed in.
/// A name appears only if it fits its area and covers no other name.
/// </summary>
public partial class MapLabels : Control
{
    private const int CountryFontSize = 18;
    private const int ProvinceFontSize = 13;
    private const int SeaFontSize = 14;

    /// <summary>Room for the name of a sea in degrees.</summary>
    private const float SeaNameWidth = 11f;

    private static readonly Color SeaNameColor = new("a9c6dc");

    private const float ProvinceZoom = 34f;

    // Names may be a little wider than their area. Otherwise most small countries would stay unnamed.
    private const float AllowedOverhang = 1.25f;

    private readonly Dictionary<CountryId, Entry> _countries = [];
    private List<Entry> _provinces = [];
    private List<Entry> _seas = [];
    private Dictionary<ProvinceId, CountryId> _owners = [];
    private MapCamera? _camera;

    /// <summary>Where each province has room and where ships gather in each sea zone, in map coordinates.</summary>
    public IReadOnlyDictionary<PlaceId, Vector2> Anchors { get; private set; } = new Dictionary<PlaceId, Vector2>();

    /// <summary>Prepares the names of a session.</summary>
    public void ShowSession(GameSession session, MapCamera camera)
    {
        if (_provinces.Count == 0)
        {
            // All sessions have the same provinces.
            var anchors = session.Geometries.ToDictionary(
                geometry => geometry.Province, geometry => LabelPlacer.Place([geometry.Polygons[0]]));
            Anchors = anchors.Select(pair => (Place: (PlaceId)pair.Key, Position: new Vector2((float)pair.Value.X, (float)pair.Value.Y)))
                .Concat(session.Seas.Select(zone => (Place: (PlaceId)zone.Id, Position: MapMeshes.Project(zone.Centre))))
                .ToDictionary(entry => entry.Place, entry => entry.Position);
            _seas = [.. session.Seas.Select(zone => new Entry(zone.Name, SeaAnchor(zone)))];
            _provinces = [.. anchors.Select(pair => new Entry(session.GetProvince(pair.Key).Definition.Name, pair.Value))];
        }

        Refresh(session);
        if (_camera is null)
        {
            _camera = camera;
            camera.ViewChanged += QueueRedraw;
        }

        QueueRedraw();
    }

    /// <summary>Places the names of countries anew whose territory has changed.</summary>
    public void Refresh(GameSession session)
    {
        var owners = session.Geometries.ToDictionary(
            geometry => geometry.Province, geometry => session.GetProvince(geometry.Province).Owner);
        var changed = owners.Where(pair => !_owners.TryGetValue(pair.Key, out var before) || before != pair.Value)
            .SelectMany(pair => _owners.TryGetValue(pair.Key, out var before) ? new[] { before, pair.Value } : [pair.Value])
            .ToHashSet();
        _owners = owners;
        foreach (var country in session.Countries.Where(country => changed.Contains(country.Id)))
        {
            _countries.Remove(country.Id);
            var owned = session.Geometries.Where(geometry => owners[geometry.Province] == country.Id).ToList();
            if (owned.Count > 0)
            {
                _countries.Add(country.Id, new Entry(country.Name, Place(country, owned)));
            }
        }

        QueueRedraw();
    }

    public override void _ExitTree()
    {
        if (_camera is not null)
        {
            _camera.ViewChanged -= QueueRedraw;
        }
    }

    public override void _Draw()
    {
        if (_camera is null)
        {
            return;
        }

        var used = new List<Rect2>();
        var detailed = _camera.Zoom.X >= ProvinceZoom;
        DrawNames(detailed ? _provinces : _countries.Values, detailed ? ProvinceFontSize : CountryFontSize, Colors.White, 0, used);

        // Ships are shown at the centre of a sea, so its name stands above.
        DrawNames(_seas, SeaFontSize, SeaNameColor, _camera.Zoom.X >= UnitLayer.FullZoom ? -84 : -30, used);
    }

    private static LabelAnchor SeaAnchor(SeaZoneDefinition zone)
    {
        var center = MapMeshes.Project(zone.Centre);
        return new LabelAnchor(center.X, center.Y, SeaNameWidth);
    }

    private void DrawNames(IEnumerable<Entry> entries, int fontSize, Color color, float offset, List<Rect2> used)
    {
        var font = GetThemeDefaultFont();
        var visible = _camera!.VisibleArea;
        var screen = GetViewportRect();
        foreach (var (name, anchor) in entries.OrderByDescending(entry => entry.Anchor.Width))
        {
            var width = font.GetStringSize(name, HorizontalAlignment.Left, -1, fontSize).X;
            if (width > anchor.Width * _camera.Zoom.X * AllowedOverhang)
            {
                continue;
            }

            var center = ((new Vector2((float)anchor.X, (float)anchor.Y) - visible.Position) * _camera.Zoom).Round() + new Vector2(0, offset);
            var box = new Rect2(center.X - (width / 2), center.Y - (fontSize / 2f), width, fontSize).Grow(3);
            if (!screen.Intersects(box) || used.Any(other => other.Intersects(box)))
            {
                continue;
            }

            used.Add(box);
            var baseline = new Vector2(box.Position.X + 3, center.Y + (fontSize * 0.36f));
            DrawStringOutline(font, baseline, name, HorizontalAlignment.Left, -1, fontSize, 5, new Color(0, 0, 0, 0.7f));
            DrawString(font, baseline, name, HorizontalAlignment.Left, -1, fontSize, color);
        }
    }

    private static LabelAnchor Place(CountryDefinition country, List<ProvinceGeometry> owned)
    {
        var home = owned.Find(geometry => geometry.Province == country.CapitalProvince) ?? owned[0];
        return LabelPlacer.Place(LabelPlacer.FindMainland(
            home.Polygons[0], owned.SelectMany(geometry => geometry.Polygons)));
    }

    private sealed record Entry(string Name, LabelAnchor Anchor);
}
